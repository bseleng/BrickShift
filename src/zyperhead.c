/* SPDX-License-Identifier: GPL-3.0-only */
/* BrickShift's pocket console, using the existing pixel-cell interface. */
#include "zyper.h"
#include <math.h>
#include <string.h>
const uint32_t zy_rgb[ZY_COLORS] = {0,0x63efbd,0x20967b,0xffac78,0xfffdef,0x142032,0xfab28e,0x142032,0xffffff,0,0};
static const char icon[12][13] = {
 "..mmmmmmmm..", ".mmmmmmmmmm.", ".miiiiiiiim.", ".miwiiiwiim.",
 ".miwiiiwiim.", ".miiiiiiiim.", ".mmmmmmmmmm.", ".mmimmmmimm.",
 ".miiimimmmm.", ".mmimmmmmms.", ".mssssssss..", "..sssssss..."
};
static double jround(double v) { return floor(v + 0.5); }
zy_look zy_look_at(const zr_pose *p)
{
	zy_look o;
	int t = (int)jround(p->tongue * 8.0f);

	memset(&o, 0, sizeof o);
	o.tilt = (int)jround(p->tilt / 2.0f) * 2;
	o.tongue = t < 0 ? 0 : t > 8 ? 8 : t;
	o.ears = (int)jround(p->ears);
	o.asleep = p->mouth >= 0.5f;
	o.squash = p->squash < 0.985f;
	o.shut = p->blink >= 0.5f;
	o.pant = p->tongue > 0.5f && p->pant > 0.5f;
	o.outline = true;
	return o;
}

void zy_grid(float h, float sc, int *n, int *cpx)
{
    *n = 14;
    *cpx = (int)fmax(1.0, jround(h * sc / 12.0));
}
void zy_origin(int n, int cpx, float sc, float cx, float cy, int *x, int *y)
{
    *x = (int)jround(cx * sc - n * cpx * 0.5);
    *y = (int)jround(cy * sc - n * cpx * 0.5);
}
void zy_outline(uint8_t *c, int w, int h, int stride)
{
#define ON(x, y) ((y) >= 0 && (y) < h && (x) >= 0 && (x) < w && c[(y) * stride + (x)] && \
                  c[(y) * stride + (x)] != ZY_OUT)
	int x, y;

	for (y = 0; y < h; y++)
		for (x = 0; x < w; x++)
			if (!c[y * stride + x] && (ON(x - 1, y) || ON(x + 1, y) || ON(x, y - 1) || ON(x, y + 1)))
				c[y * stride + x] = ZY_OUT;
#undef ON
}

bool zy_head(int n, const zy_look *o, zy_frame *f)
{
    if (n < 3 || n > ZY_MAX) return false;
    memset(f, 0, sizeof *f);
    f->n = f->w = f->h = n;
    for (int j = 1; j < n-1; j++) {
        int y = (j-1)*12/(n-2);
        for (int i = 1; i < n-1; i++) {
            char c = icon[y][(i-1)*12/(n-2)];
            if (c == 'w' && y == 3 && (o->shut || o->asleep)) c = 'i';
            f->c[j][i] = c == 'm' ? ZY_COAT : c == 's' ? ZY_CAP : c == 'i' ? ZY_INK : c == 'w' ? ZY_BEARD : ZY_NONE;
        }
    }
    if (o->outline) zy_outline(&f->c[0][0], n, n, ZY_MAX);
    return true;
}
