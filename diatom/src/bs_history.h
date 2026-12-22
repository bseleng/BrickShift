/* SPDX-License-Identifier: GPL-3.0-only */
#ifndef BRICKSHIFT_HISTORY_H
#define BRICKSHIFT_HISTORY_H

#include <stdbool.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

/* A session-local stack. The core may change its state size between frames.
 * Keep actual sizes and drop oldest entries before allocating. Never write
 * any of these to disk, including the game's quick slot. */
#define BS_HISTORY_BYTES (16u * 1024u * 1024u)
#define BS_HISTORY_SLOTS 100
#define BS_HISTORY_STEP 6

typedef struct {
	uint8_t *data;
	size_t bytes;
	uint32_t progress;
} bs_snapshot;

typedef struct {
	bs_snapshot slots[BS_HISTORY_SLOTS];
	size_t bytes;
	unsigned first, count, ticks, slow;
	bool allowed, failed, held, playing;
} bs_history;

static inline bool bs_supported(const char *path)
{
	static const char *const cores[] = {
		"fceumm", "snes9x2010", "snes9x", "mgba", "gpsp",
		"genesis_plus_gx", "picodrive", "mednafen_pce_fast"
	};
	const char *base = strrchr(path, '/');
	base = base ? base + 1 : path;
	for (size_t i = 0; i < sizeof cores / sizeof cores[0]; i++) {
		size_t n = strlen(cores[i]);
		if (!strncmp(base, cores[i], n) && (!base[n] || !strcmp(base + n, "_libretro.so")))
			return true;
	}
	return false;
}

static inline void bs_drop(bs_history *h, unsigned pos)
{
	bs_snapshot *s = &h->slots[pos];
	h->bytes -= s->bytes + s->progress;
	free(s->data);
	*s = (bs_snapshot){0};
	h->count--;
}

static inline void bs_clear(bs_history *h)
{
	while (h->count) bs_drop(h, (h->first + h->count - 1) % BS_HISTORY_SLOTS);
	h->first = h->ticks = 0;
	h->held = h->playing = false;
}

static inline bs_snapshot *bs_push(bs_history *h, size_t n, uint32_t progress)
{
	if (!n || n > BS_HISTORY_BYTES / 8 || progress > BS_HISTORY_BYTES / 8 - n)
		return NULL;
	while (h->count == BS_HISTORY_SLOTS || h->bytes + n + progress > BS_HISTORY_BYTES) {
		bs_drop(h, h->first);
		h->first = (h->first + 1) % BS_HISTORY_SLOTS;
	}
	bs_snapshot *s = &h->slots[(h->first + h->count) % BS_HISTORY_SLOTS];
	s->data = malloc(n + progress);
	if (!s->data) return NULL;
	s->bytes = n;
	s->progress = progress;
	h->bytes += n + progress;
	h->count++;
	return s;
}

/* Return true for a replay frame. Run the core once after restoring so it
 * supplies both the video and the next input poll. Keep the oldest state
 * until release, even if the player holds the chord past the start. */
static inline bool bs_step(bs_history *h, size_t (*size)(void), bool (*save)(void *,size_t),
                           bool (*load)(const void *,size_t), uint32_t (*progress_size)(void),
                           bool (*pack)(uint8_t *,uint32_t), void (*unpack)(const uint8_t *,uint32_t))
{
	if (h->failed || !h->allowed) return false;
	if (h->held && h->count) {
		if (h->playing && ++h->ticks < 2) return true;
		if (h->playing && h->count > 1)
			bs_drop(h, (h->first + h->count - 1) % BS_HISTORY_SLOTS);
		bs_snapshot *s = &h->slots[(h->first + h->count - 1) % BS_HISTORY_SLOTS];
		if (!load(s->data, s->bytes)) goto failed;
		unpack(s->progress ? s->data + s->bytes : NULL, s->progress);
		h->ticks = 0;
		h->playing = true;
		return true;
	}
	if (h->playing) {
		h->ticks = 0;
		h->playing = false;
	}
	if (++h->ticks >= BS_HISTORY_STEP) {
		h->ticks = 0;
		uint32_t p = progress_size();
		bs_snapshot *s = bs_push(h, size(), p);
		if (!s || !save(s->data, s->bytes) || (p && !pack(s->data + s->bytes, p))) goto failed;
	}
	return false;
failed:
	bs_clear(h);
	h->failed = true;
	return false;
}
#endif
