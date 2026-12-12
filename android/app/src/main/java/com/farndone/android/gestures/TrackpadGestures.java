package com.farndone.android.gestures;

/**
 * The brain of the trackpad: turns finger touches into mouse actions, like a laptop touchpad.
 *
 *   one finger slides        → the cursor moves
 *   tap                      → left click
 *   tap, tap                 → double click
 *   tap, then touch and slide → drag (hold the left button while moving): selects text, moves windows
 *   two-finger tap           → right click
 *   two fingers slide        → scroll
 *
 * It knows nothing about Android screens: it receives simple numbers (where, when, how many fingers)
 * and calls {@link Actions}. So it can be tested on the PC with fake touches.
 */
public final class TrackpadGestures {

    /** What the gestures produce. The trackpad screen sends each one to the PC. */
    public interface Actions {
        void move(int dx, int dy);

        void click(String button, int count);

        void button(String button, boolean down);

        void scroll(int steps);
    }

    /** "Run this later": a Handler on the phone, a fake clock in the tests. */
    public interface Scheduler {
        void runLater(Runnable task, long delayMs);

        void cancel(Runnable task);
    }

    /** A touch shorter than this, that did not move, is a tap. */
    static final long TAP_MAX_MS = 250;
    /** After a tap, we wait this long for a second touch before clicking (it may become a double tap or a drag). */
    static final long SECOND_TAP_WAIT_MS = 250;

    private static final String LEFT = "left";
    private static final String RIGHT = "right";

    private final Actions actions;
    private final Scheduler scheduler;
    private final float touchSlopPx;
    private final ScrollConverter scroller;

    private float pcPixelsPerPx = 1;
    private boolean naturalScrolling = true;

    // ----- The current touch (from the first finger down to the last finger up) -----
    private long downTime;
    private float downX;
    private float downY;
    private float lastX;
    private float lastY;
    private float remainderX; // movement smaller than 1 PC pixel, kept for the next event
    private float remainderY;
    private int maxFingers;
    private boolean moved;
    private boolean dragging;
    private boolean secondTouch; // this touch started just after a tap

    // A tap is waiting: if no second touch comes in time, it becomes a click
    private boolean clickWaiting;
    private final Runnable delayedClick = this::clickNow;

    private void clickNow() {
        clickWaiting = false;
        actions.click(LEFT, 1);
    }

    /**
     * @param touchSlopPx  a finger moving less than this (in pixels) is still "not moving" (a tap)
     * @param scrollStepPx how far two fingers slide for one wheel step
     */
    public TrackpadGestures(Actions actions, Scheduler scheduler, float touchSlopPx, float scrollStepPx) {
        this.actions = actions;
        this.scheduler = scheduler;
        this.touchSlopPx = touchSlopPx;
        this.scroller = new ScrollConverter(scrollStepPx);
    }

    /** How many PC pixels for one phone pixel (from the "Cursor speed" setting and the screen density). */
    public void setSpeed(float pcPixelsPerPx) {
        this.pcPixelsPerPx = pcPixelsPerPx;
    }

    public void setNaturalScrolling(boolean natural) {
        this.naturalScrolling = natural;
    }

    /** The first finger touches the trackpad. */
    public void onFirstFingerDown(float x, float y, long time) {
        secondTouch = clickWaiting;
        if (clickWaiting) {
            // A second touch right after a tap: wait to see if it is a double tap or a drag
            scheduler.cancel(delayedClick);
            clickWaiting = false;
        }

        downTime = time;
        downX = x;
        downY = y;
        lastX = x;
        lastY = y;
        remainderX = 0;
        remainderY = 0;
        maxFingers = 1;
        moved = false;
        dragging = false;
        scroller.reset();
    }

    /**
     * The number of fingers changed (a second finger came, or one left).
     * The position "jumps" to another finger, so we restart from there instead of moving the cursor.
     */
    public void onFingerCountChanged(int fingers, float x, float y) {
        maxFingers = Math.max(maxFingers, fingers);
        lastX = x;
        lastY = y;
    }

    /** The finger(s) moved. x, y = the first finger. */
    public void onMove(int fingers, float x, float y) {
        if (!moved) {
            if (Math.hypot(x - downX, y - downY) < touchSlopPx) {
                return; // still a tap, a finger is never perfectly still
            }
            moved = true;
            lastX = x;
            lastY = y;
            if (secondTouch && maxFingers == 1) {
                // Tap, then touch and slide: drag
                dragging = true;
                actions.button(LEFT, true);
            }
            return;
        }

        float dx = x - lastX;
        float dy = y - lastY;
        lastX = x;
        lastY = y;

        if (fingers >= 2) {
            int steps = scroller.toSteps(dy, naturalScrolling);
            if (steps != 0) {
                actions.scroll(steps);
            }
            return;
        }

        // Keep the part smaller than 1 PC pixel: slow, precise movements are not lost
        remainderX += dx * pcPixelsPerPx;
        remainderY += dy * pcPixelsPerPx;
        int moveX = (int) remainderX;
        int moveY = (int) remainderY;
        remainderX -= moveX;
        remainderY -= moveY;
        if (moveX != 0 || moveY != 0) {
            actions.move(moveX, moveY);
        }
    }

    /** The last finger left the trackpad. */
    public void onLastFingerUp(long time) {
        boolean tap = !moved && time - downTime <= TAP_MAX_MS;

        if (dragging) {
            actions.button(LEFT, false);
        } else if (tap && maxFingers >= 2) {
            actions.click(RIGHT, 1);
        } else if (tap && secondTouch) {
            actions.click(LEFT, 2);
        } else if (tap) {
            // Maybe the start of a double tap or a drag: click a bit later if nothing follows
            clickWaiting = true;
            scheduler.runLater(delayedClick, SECOND_TAP_WAIT_MS);
        } else if (secondTouch) {
            // Tap, then a long touch that did not move: the first tap still counts as a click
            actions.click(LEFT, 1);
        }
        secondTouch = false;
        dragging = false;
    }

    /** The screen is leaving (Android cancelled the touch): never leave the button pressed. */
    public void cancel() {
        if (dragging) {
            actions.button(LEFT, false);
        }
        if (clickWaiting) {
            scheduler.cancel(delayedClick);
            clickWaiting = false;
        }
        dragging = false;
        secondTouch = false;
    }
}
