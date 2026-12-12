package com.farndone.android.gestures;

/**
 * Turns a finger sliding up or down into mouse wheel steps.
 * One step every {@code stepPx} pixels. What is left (less than one step) is kept for
 * the next movement, so slow scrolling still works instead of being lost.
 */
public final class ScrollConverter {

    private final float stepPx;
    private float pending;

    public ScrollConverter(float stepPx) {
        this.stepPx = stepPx;
    }

    /**
     * @param fingerDy how far the finger moved, in pixels (negative = up, like Android's screen)
     * @param natural  true: the page follows the finger, like on a phone (finger up = page goes up
     *                 = wheel turned DOWN). false: the opposite, like a classic mouse wheel.
     * @return the wheel steps to send (positive = wheel up), 0 if not enough movement yet
     */
    public int toSteps(float fingerDy, boolean natural) {
        // Wheel up is positive, finger up is negative: "natural" keeps the sign, classic flips it
        pending += natural ? fingerDy : -fingerDy;
        int steps = (int) (pending / stepPx);
        pending -= steps * stepPx;
        return steps;
    }

    /** A new gesture starts from zero. */
    public void reset() {
        pending = 0;
    }
}
