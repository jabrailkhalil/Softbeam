#pragma once
#include <stdint.h>

// Returns a nonzero route only for an unambiguous readable display.
int SBRead(uint32_t display, int *current, int *maximum);
int SBSet(uint32_t display, int route, int value);
