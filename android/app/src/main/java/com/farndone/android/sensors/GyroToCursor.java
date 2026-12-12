package com.farndone.android.sensors;

/**
 * The maths of the laser pointer: turns the gyroscope (how fast the phone turns)
 * into cursor movements. No Android inside, so it can be tested on the PC.
 *
 * Hold the phone like a TV remote, top pointing at the screen:
 *   turn it left / right (around the vertical axis of the room)   → cursor left / right
 *   tilt it up / down    (around the axis going across the phone) → cursor up / down
 */
public final class GyroToCursor {

    /** PC pixels for one radian of rotation (about 57°). Turning the phone ~30° crosses a big screen. */
    static final float PIXELS_PER_RADIAN = 1500f;
    /**
     * Rotations slower than this (radians per second) are ignored: a hand is never perfectly still,
     * and the sensor has a little noise. Without it the cursor would tremble.
     */
    static final float DEAD_ZONE = 0.03f;
    /** 0..1: how much of the new reading we take. Lower = smoother but a bit slower to react. */
    static final float SMOOTHING = 0.5f;

    private float smoothPitch;
    private float smoothYaw;
    private float remainderX; // movement smaller than 1 pixel, kept for the next reading
    private float remainderY;

    /**
     * One gyroscope reading.
     *
     * @param pitchRate tilting speed, top going up = positive (radians per second)
     * @param yawRate   turning speed, turning left = positive (radians per second)
     * @param seconds   time since the previous reading
     * @return {dx, dy} in PC pixels (can be {0, 0})
     */
    public int[] update(float pitchRate, float yawRate, float seconds) {
        // Exponential smoothing: a mix of the new reading and the previous ones
        smoothPitch += SMOOTHING * (pitchRate - smoothPitch);
        smoothYaw += SMOOTHING * (yawRate - smoothYaw);

        float pitch = Math.abs(smoothPitch) < DEAD_ZONE ? 0 : smoothPitch;
        float yaw = Math.abs(smoothYaw) < DEAD_ZONE ? 0 : smoothYaw;

        // Rotation speed × time = angle turned; × pixels per radian = distance on screen.
        // Turning left must move the cursor left (negative x): hence the minus.
        // Tilting the top up must move the cursor up (negative y on screens): same.
        remainderX += -yaw * seconds * PIXELS_PER_RADIAN;
        remainderY += -pitch * seconds * PIXELS_PER_RADIAN;

        int dx = (int) remainderX;
        int dy = (int) remainderY;
        remainderX -= dx;
        remainderY -= dy;
        return new int[]{dx, dy};
    }

    /** The button was released: the next press starts fresh. */
    public void reset() {
        smoothPitch = 0;
        smoothYaw = 0;
        remainderX = 0;
        remainderY = 0;
    }
}
