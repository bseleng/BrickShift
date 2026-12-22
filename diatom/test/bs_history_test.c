/* SPDX-License-Identifier: GPL-3.0-only */
#include <assert.h>
#include <stdio.h>
#include "bs_history.h"
#include "chord.h"

static unsigned frame, score;
static size_t state_size(void) { return 64 + frame % 7; }
static bool save(void *p, size_t n) { assert(n == state_size()); memcpy(p, &frame, sizeof frame); return true; }
static bool load(const void *p, size_t n) { memcpy(&frame, p, sizeof frame); return n == state_size(); }
static uint32_t progress_size(void) { return sizeof score; }
static bool pack(uint8_t *p, uint32_t n) { memcpy(p, &score, n); return true; }
static void unpack(const uint8_t *p, uint32_t n) { memcpy(&score, p, n); }
static bool tick(bs_history *h) { return bs_step(h, state_size, save, load, progress_size, pack, unpack); }

int main(void)
{
	bs_history h = {0};
	assert(!bs_supported("flycastrophe_libretro.so") && !bs_supported("fbneo_libretro.so"));
	assert(bs_supported("/cores/snes9x2010_libretro.so") && bs_supported("mgba_libretro.so"));
	assert(!tick(&h) && h.bytes == 0);
	h.allowed = true;
	for (frame = 1; frame <= 720; frame++) {
		score = frame * 3;
		assert(!tick(&h));
	}
	assert(h.count == 100);
	h.held = true;
	for (unsigned i = 0; i < 105; i++) {
		assert(tick(&h));
		assert(frame == 720 - 6 * (i > 99 ? 99 : i) && score == frame * 3);
		assert(tick(&h));
	}
	h.held = false;
	assert(!tick(&h));
	bs_clear(&h);
	assert(!h.count && !h.bytes);
	for (int i = 0; i < 40; i++) {
		assert(bs_push(&h, 1024 * 1024, 0));
		assert(h.bytes <= BS_HISTORY_BYTES);
	}
	assert(!bs_push(&h, SIZE_MAX, 0));
	bs_clear(&h);

	int key[CHORD_ACTS], global[MCHORD_ACTS];
	chord c;
	mchord m;
	chord_reset(&c);
	mchord_reset(&m, 0);
	assert(chord_keys_parse("save:up,load:down,rewind:left,ffwd:right", key));
	chord_set_keys(&c, key);
	mchord_game(&m, &c, chord_keys(&c));
	for (int i = 0; i < CHORD_ACTS; i++) {
		if (key[i] < 0) continue;
		unsigned acts = 0;
		uint32_t dir = DIATOM_BIT(key[i]), menu = DIATOM_BIT(DIATOM_BTN_MENU);
		assert(!mchord_poll(&m, dir, dir, &acts) && !acts);
		assert(!mchord_poll(&m, dir | menu, menu, &acts) && !acts);
		mchord_poll(&m, menu, 0, &acts);
		assert(mchord_poll(&m, menu | dir, dir, &acts) == dir);
		assert(acts == (1u << (MCHORD_ACTS + i)));
		acts = 0;
		assert(mchord_poll(&m, dir, 0, &acts) == dir && !acts);
		assert(!mchord_poll(&m, 0, 0, &acts));
	}
	assert(mchord_keys_parse("shot:up,lock:left", global));
	mchord_set_keys(&m, global);
	mchord_game(&m, &c, chord_keys(&c));
	assert(!m.game[DIATOM_BTN_UP] && !m.game[DIATOM_BTN_LEFT]);
	puts("PASS history, variable sizes, achievements, memory cap, D-pad chords and conflicts");
	return 0;
}
