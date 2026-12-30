#pragma once
// Brutal gore: what each round does to a man, for the server (who is behind him: weaputils.cpp
// BulletAttack) and the client (the hole it makes: cg_brutalgore.cpp BG_Round) alike.
//
// Reach is how far it goes through flesh, in metres, before it is spent; bone costs six times as much
// there. Harm is its share of shooting a limb off, in the one place: a whole one comes off at 1 (an
// arm; a thigh takes half as many again). Rounds of the same cartridge do the same, whatever they
// are fired from and however much damage the game gives that weapon.

typedef struct {
    float reach, harm;
} bgRound_t;

static inline bgRound_t BG_RoundOf(int calibre)
{
    static const bgRound_t rounds[8] = {
        {1.10f, 0.270f}, // (unknown: as a rifle's)
        {0.65f, 0.040f}, // BG_CALIBRE_PISTOL  .45 ACP, .455
        {1.10f, 0.270f}, // BG_CALIBRE_RIFLE   .30-06, 7.92x57, .303
        {0.18f, 0.054f}, // BG_CALIBRE_PELLET  one of a load of shot
        {2.50f, 1.240f}, // BG_CALIBRE_HEAVY   12.7 mm and up
        {0.75f, 0.035f}, // BG_CALIBRE_9MM     9x19, 7.62x25
        {0.80f, 0.160f}, // BG_CALIBRE_MEDIUM  7.92x33, .30 Carbine
        {0.30f, 0.015f}, // BG_CALIBRE_SMALL   .22
    };
    return rounds[calibre & BG_CALIBRE_ROUND];
}

// about how much of its reach a man takes, hit there (the server has no voxels to ask)
static inline float BG_BodyCost(int location)
{
    switch (location) {
    case HITLOC_HEAD:
    case HITLOC_HELMET:
        return 0.35f;
    case HITLOC_NECK:
        return 0.20f;
    case HITLOC_PELVIS:
        return 0.45f;
    case HITLOC_R_ARM_UPPER:
    case HITLOC_L_ARM_UPPER:
    case HITLOC_R_ARM_LOWER:
    case HITLOC_L_ARM_LOWER:
        return 0.18f;
    case HITLOC_R_HAND:
    case HITLOC_L_HAND:
    case HITLOC_R_FOOT:
    case HITLOC_L_FOOT:
        return 0.10f;
    case HITLOC_R_LEG_UPPER:
    case HITLOC_L_LEG_UPPER:
        return 0.30f;
    case HITLOC_R_LEG_LOWER:
    case HITLOC_L_LEG_LOWER:
        return 0.22f;
    default:
        return 0.38f; // the trunk
    }
}

// what is left of a round (0 to 1) after a man hit there: under an eighth, it stayed in him
static inline float BG_RoundLeft(int calibre, float left, int location)
{
    calibre &= BG_CALIBRE_ROUND;
    if (calibre == BG_CALIBRE_PELLET) {
        return 0;
    }
    left -= BG_BodyCost(location) / BG_RoundOf(calibre).reach;
    return left < 0.125f ? 0 : left;
}

// and that, packed into the calibre byte in eighths
#define BG_CALIBRE_SPENT(left) (((int)(8.5f - (left) * 8.0f) & 7) << 3)
#define BG_CALIBRE_LEFT(calibre) ((8 - (((calibre) >> 3) & 7)) / 8.0f)
