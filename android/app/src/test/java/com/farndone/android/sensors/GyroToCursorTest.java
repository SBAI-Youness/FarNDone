package com.farndone.android.sensors;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

/** The laser pointer maths, with made-up gyroscope readings (50 per second, like the real sensor). */
public class GyroToCursorTest {

    private static final float READING = 0.02f; // seconds between two readings

    @Test
    public void handStandingStillDoesNotMoveTheCursor() {
        GyroToCursor maths = new GyroToCursor();
        int[] total = {0, 0};
        // Tiny noise, like a real sensor on a still hand
        for (int i = 0; i < 100; i++) {
            float noise = (i % 2 == 0 ? 0.01f : -0.01f);
            add(total, maths.update(noise, noise, READING));
        }
        assertArrayEquals(new int[]{0, 0}, total);
    }

    @Test
    public void turningLeftMovesTheCursorLeft() {
        int[] total = turn(0, 1f); // 1 radian per second to the left, for 1 second
        assertTrue("x: " + total[0], total[0] < -1000);
        assertTrue("y: " + total[1], total[1] == 0);
    }

    @Test
    public void turningRightMovesTheCursorRight() {
        int[] total = turn(0, -1f);
        assertTrue(total[0] > 1000);
    }

    @Test
    public void tiltingUpMovesTheCursorUp() {
        int[] total = turn(1f, 0);
        assertTrue(total[1] < -1000);
        assertTrue(total[0] == 0);
    }

    @Test
    public void turningAboutOneRadianGivesAboutTheChosenDistance() {
        int[] total = turn(0, -1f);
        // Smoothing makes the first readings a bit smaller: close to, but not more than, 1500 px
        assertTrue("x: " + total[0], total[0] > 1400 && total[0] <= GyroToCursor.PIXELS_PER_RADIAN);
    }

    /** 50 readings (1 second) at the same rotation speed; returns the total cursor movement. */
    private static int[] turn(float pitchRate, float yawRate) {
        GyroToCursor maths = new GyroToCursor();
        int[] total = {0, 0};
        for (int i = 0; i < 50; i++) {
            add(total, maths.update(pitchRate, yawRate, READING));
        }
        return total;
    }

    private static void add(int[] total, int[] move) {
        total[0] += move[0];
        total[1] += move[1];
    }
}
