/* SPDX-License-Identifier: GPL-3.0-only */
#include "zyper.h"
#include "design.h"
#include <math.h>
#include <string.h>
#define PI_F 3.14159265f
void zy_body(const zy_body_pose *p, uint32_t now, uint8_t cells[ZY_BODY_ROWS][ZY_BODY_COLS])
{
    zy_look o = zy_rest();
    zy_frame f;
    int size = p->curled ? 18 : 26;
    int lift = p->air ? 3 : (p->gait != ZY_BODY_STAND && (now/130)%2 ? 1 : 0);
    memset(cells, 0, ZY_BODY_ROWS * ZY_BODY_COLS);
    o.shut = p->shut || p->curled;
    o.outline = false;
    if (!zy_head(size, &o, &f)) return;
    for (int y = 0; y < size; y++)
        memcpy(cells[ZY_BODY_ROWS-2-size+y-lift]+(ZY_BODY_COLS-size)/2, f.c[y], (size_t)size);
}
void zy_body_zee_cell(int *col, int *row)
{
	*col = 31;
	*row = 27;
}

/* z, z and Z, by row, top first: the beard's white */
static const char *const ZEE[ZY_ZEES][6] = {
	{ "1111", "0010", "0100", "1111" },
	{ "11111", "00010", "00100", "01000", "11111" },
	{ "111111", "000010", "000100", "001000", "010000", "111111" },
};

void zy_zee(int i, uint8_t c[ZY_ZEE_MAX][ZY_ZEE_MAX], int *w, int *h)
{
	const int n = i < 0 ? 0 : i >= ZY_ZEES ? ZY_ZEES - 1 : i;
	const int rows = n + 4, cols = (int)strlen(ZEE[n][0]);
	int x, y;

	memset(c, ZY_NONE, ZY_ZEE_MAX * ZY_ZEE_MAX);
	for (y = 0; y < rows; y++)
		for (x = 0; x < cols; x++)
			if (ZEE[n][y][x] == '1') c[y + 1][x + 1] = ZY_BEARD;
	*w = cols + 2;
	*h = rows + 2;
	zy_outline(&c[0][0], *w, *h, ZY_ZEE_MAX);
}

float zy_zee_at(int i, uint32_t t, int *dx, int *dy)
{
	const unsigned period = DS_MS_ZYPER_Z;
	const float ph = (float)((t + (unsigned)i * period / ZY_ZEES) % period) / (float)period;
	const float in = t >= 900u ? 1.0f : (float)t / 900.0f;

	/* each in a lane of its own, a step up and along from the last's, so
	 * none covers another; each drifts up three cells as it shows */
	*dx = (int)lroundf(1.0f + (float)i * 7.0f + ph);
	*dy = (int)lroundf(2.0f + (float)i * 5.0f + ph * 3.0f);
	return sinf(PI_F * ph) * in;
}
