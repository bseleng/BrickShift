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

static void adaptive_gba(void)
{
	assert(bs_gba_mode("/cores/mgba_libretro.so", 240, 160));
	assert(bs_gba_mode("gpsp", 240, 160));
	assert(!bs_gba_mode("mgba", 160, 144));
	assert(!bs_gba_mode("snes9x", 240, 160));
	bs_history h = { .allowed = true, .gba = true };
	/* The GBA trace averaged 4.82 ms at 60.23 Hz. */
	for (frame = 1; frame <= 42; ++frame) {
		bool due = bs_due(&h);
		unsigned before = h.count;
		assert(!tick(&h));
		assert(due == (h.count != before));
		if (due) bs_measure(&h, 4820, 16603);
		assert(h.sparse == (frame >= 18) && !h.failed);
	}
	assert(h.count == 5 && bs_spacing(&h) == 12);
	h.held = true;
	for (unsigned i = 0; i < 10; ++i) {
		assert(!bs_due(&h) && tick(&h));
		assert(frame == (i < 4 ? 42u : i < 8 ? 30u : 18u));
	}
	h.held = false;
	assert(bs_power_raised(&h) && h.count == 3 && bs_spacing(&h) == 6);
	for (int i = 0; i < 6; ++i) bs_measure(&h, 9000, 16603);
	assert(h.failed && h.overloaded && !h.bytes);
	assert(bs_power_raised(&h) && !h.failed);
	for (int i = 0; i < 6; ++i) bs_measure(&h, 2000, 16603);
	assert(!h.failed && !h.sparse);
	h.failed = true;
	assert(!bs_power_raised(&h) && h.failed);
	h = (bs_history){ .allowed = true };
	for (int i = 0; i < 3; ++i) bs_measure(&h, 4820, 16603);
	assert(h.failed && !h.sparse && !bs_power_raised(&h));
	puts("PASS adaptive GBA, mixed replay, power recovery, hard failures and legacy guard");
}

int main(void)
{
	adaptive_gba();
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
	assert(chord_keys_parse("display:up,load:down,rewind:left,shader:right", key));
	chord_set_keys(&c, key);
	for (int i = 0; i < CHORD_ACTS; i++) {
		if (key[i] < 0) continue;
		uint32_t dir = DIATOM_BIT(key[i]), sel = DIATOM_BIT(DIATOM_BTN_SELECT);
		uint32_t menu = DIATOM_BIT(DIATOM_BTN_MENU), live = chord_keys(&c);
		unsigned acts = 0;
		assert(!mchord_poll(&m, menu | dir, dir, &acts) && !acts);
		mchord_poll(&m, 0, 0, &acts);
		chord_out o = chord_turn(&c, dir, 0, 0, live);
		assert(!o.hide && !o.acts);
		chord_turn(&c, 0, dir, 10, live);
		chord_turn(&c, sel, 0, 100, live);
		o = chord_turn(&c, sel | dir, sel, 120, live);
		assert(o.acts == (1u << i) && (o.hide & dir) && (o.hide & sel));
		assert(chord_holding(&c, (chord_act)i));
		o = chord_turn(&c, sel | dir, sel | dir, 140, live);
		assert(!o.acts && (o.hide & dir));
		o = chord_turn(&c, 0, sel | dir, 160, live);
		assert(!o.hide && !chord_holding(&c, (chord_act)i));
		o = chord_turn(&c, sel | dir, 0, 200, live & ~dir);
		assert(!o.acts && !(o.hide & dir));
		chord_turn(&c, 0, sel | dir, 220, live);
	}
	assert(mchord_keys_parse("shot:up,lock:left", global));
	mchord_set_keys(&m, global);
	unsigned acts = 0;
	uint32_t left = DIATOM_BIT(DIATOM_BTN_LEFT);
	assert(mchord_poll(&m, DIATOM_BIT(DIATOM_BTN_MENU) | left, left, &acts) == left);
	assert(acts == (1u << MCHORD_LOCK));
	puts("PASS history, variable sizes, achievements, memory cap, D-pad chords and conflicts");
	return 0;
}
