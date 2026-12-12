package com.farndone.android.gestures;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertTrue;

import org.junit.Before;
import org.junit.Test;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

/**
 * Every trackpad gesture, played with fake fingers and a fake clock.
 * Actions are written as short words: "move 10 0", "click left 1", "button left down", "scroll -2".
 */
public class TrackpadGesturesTest {

    private static final float SLOP = 10;   // a finger moving less than 10 px is still a tap
    private static final float STEP = 40;   // 40 px of two-finger slide = 1 wheel step

    private final List<String> actions = new ArrayList<>();
    private final FakeScheduler scheduler = new FakeScheduler();
    private TrackpadGestures gestures;

    @Before
    public void setUp() {
        gestures = new TrackpadGestures(new RecordActions(), scheduler, SLOP, STEP);
        gestures.setSpeed(1);
    }

    // ----- Moving -----

    @Test
    public void slidingMovesTheCursor() {
        gestures.onFirstFingerDown(100, 100, 0);
        gestures.onMove(1, 120, 100);  // crosses the slop: the movement starts from here
        gestures.onMove(1, 150, 110);
        gestures.onMove(1, 140, 110);
        gestures.onLastFingerUp(500);

        assertEquals(Arrays.asList("move 30 10", "move -10 0"), actions);
    }

    @Test
    public void tinyMovementsAreNotLost() {
        gestures.setSpeed(0.5f); // half speed: 1 phone pixel = half a PC pixel
        gestures.onFirstFingerDown(0, 0, 0);
        gestures.onMove(1, 20, 0);
        for (int x = 21; x <= 24; x++) {
            gestures.onMove(1, x, 0); // 4 moves of 1 px = 4 half pixels = 2 PC pixels
        }

        assertEquals(Arrays.asList("move 1 0", "move 1 0"), actions);
    }

    @Test
    public void speedMultipliesTheMovement() {
        gestures.setSpeed(2);
        gestures.onFirstFingerDown(0, 0, 0);
        gestures.onMove(1, 20, 0);
        gestures.onMove(1, 30, 5);

        assertEquals(Arrays.asList("move 20 10"), actions);
    }

    // ----- Clicking -----

    @Test
    public void tapIsALeftClick_afterAShortWait() {
        tap(0);
        assertTrue(actions.isEmpty()); // maybe a double tap is coming: wait

        scheduler.runPending();
        assertEquals(Arrays.asList("click left 1"), actions);
    }

    @Test
    public void tapThatMovedALittleIsStillATap() {
        gestures.onFirstFingerDown(100, 100, 0);
        gestures.onMove(1, 105, 103); // less than the slop: a finger is never perfectly still
        gestures.onLastFingerUp(100);
        scheduler.runPending();

        assertEquals(Arrays.asList("click left 1"), actions);
    }

    @Test
    public void longTouchIsNotAClick() {
        gestures.onFirstFingerDown(100, 100, 0);
        gestures.onLastFingerUp(TrackpadGestures.TAP_MAX_MS + 100);
        scheduler.runPending();

        assertTrue(actions.isEmpty());
    }

    @Test
    public void doubleTapIsADoubleClick() {
        tap(0);
        tap(150);
        scheduler.runPending();

        assertEquals(Arrays.asList("click left 2"), actions);
    }

    @Test
    public void twoFingerTapIsARightClick() {
        gestures.onFirstFingerDown(100, 100, 0);
        gestures.onFingerCountChanged(2, 100, 100);
        gestures.onFingerCountChanged(1, 100, 100);
        gestures.onLastFingerUp(120);
        scheduler.runPending();

        assertEquals(Arrays.asList("click right 1"), actions);
    }

    // ----- Dragging -----

    @Test
    public void tapThenSlideIsADrag() {
        tap(0);
        gestures.onFirstFingerDown(100, 100, 150);
        gestures.onMove(1, 120, 100);
        gestures.onMove(1, 170, 100);
        gestures.onLastFingerUp(900);
        scheduler.runPending();

        assertEquals(Arrays.asList("button left down", "move 50 0", "button left up"), actions);
    }

    @Test
    public void leavingTheScreenDuringADragReleasesTheButton() {
        tap(0);
        gestures.onFirstFingerDown(100, 100, 150);
        gestures.onMove(1, 120, 100);
        gestures.cancel(); // Android cancelled the touch (a call came, the screen changed...)

        assertEquals(Arrays.asList("button left down", "button left up"), actions);
    }

    @Test
    public void tapThenLongStillTouchKeepsTheFirstClick() {
        tap(0);
        gestures.onFirstFingerDown(100, 100, 150);
        gestures.onLastFingerUp(150 + TrackpadGestures.TAP_MAX_MS + 100);

        assertEquals(Arrays.asList("click left 1"), actions);
    }

    // ----- Scrolling -----

    @Test
    public void twoFingersSlidingScroll_natural() {
        gestures.setNaturalScrolling(true);
        gestures.onFirstFingerDown(100, 300, 0);
        gestures.onFingerCountChanged(2, 100, 300);
        gestures.onMove(2, 100, 280);  // crosses the slop
        gestures.onMove(2, 100, 200);  // finger up 80 px = 2 steps; natural: page follows = wheel down
        gestures.onLastFingerUp(500);

        assertEquals(Arrays.asList("scroll -2"), actions);
    }

    @Test
    public void twoFingersSlidingScroll_classic() {
        gestures.setNaturalScrolling(false);
        gestures.onFirstFingerDown(100, 300, 0);
        gestures.onFingerCountChanged(2, 100, 300);
        gestures.onMove(2, 100, 280);
        gestures.onMove(2, 100, 200);

        assertEquals(Arrays.asList("scroll 2"), actions);
    }

    @Test
    public void twoFingersSlidingIsNotARightClick() {
        gestures.onFirstFingerDown(100, 300, 0);
        gestures.onFingerCountChanged(2, 100, 300);
        gestures.onMove(2, 100, 280);
        gestures.onMove(2, 100, 270);
        gestures.onLastFingerUp(100);
        scheduler.runPending();

        assertTrue(actions.isEmpty());
    }

    // ----- Helpers -----

    private void tap(long time) {
        gestures.onFirstFingerDown(100, 100, time);
        gestures.onLastFingerUp(time + 60);
    }

    private final class RecordActions implements TrackpadGestures.Actions {
        @Override
        public void move(int dx, int dy) {
            actions.add("move " + dx + " " + dy);
        }

        @Override
        public void click(String button, int count) {
            actions.add("click " + button + " " + count);
        }

        @Override
        public void button(String button, boolean down) {
            actions.add("button " + button + (down ? " down" : " up"));
        }

        @Override
        public void scroll(int steps) {
            actions.add("scroll " + steps);
        }
    }

    /** Keeps the "run later" tasks; the test decides when the time has passed. */
    private static final class FakeScheduler implements TrackpadGestures.Scheduler {
        private final List<Runnable> pending = new ArrayList<>();

        @Override
        public void runLater(Runnable task, long delayMs) {
            pending.add(task);
        }

        @Override
        public void cancel(Runnable task) {
            pending.remove(task);
        }

        void runPending() {
            List<Runnable> tasks = new ArrayList<>(pending);
            pending.clear();
            tasks.forEach(Runnable::run);
        }
    }
}
