package com.farndone.android;

import android.content.Context;
import android.content.SharedPreferences;

/**
 * The 3 settings of the Media screen, saved on the phone (SharedPreferences),
 * so they are the same after closing the app.
 */
public final class Settings {

    /**
     * How far the PC cursor moves for each "dp" (density-independent pixel) the finger moves.
     * dp, not real pixels: the trackpad feels the same on a small and on a sharp phone.
     * The PC also adds its own mouse acceleration on top, like with a real mouse.
     */
    public enum CursorSpeed {
        SLOW(1.2f, R.string.speed_slow),
        MEDIUM(2.0f, R.string.speed_medium),
        FAST(3.0f, R.string.speed_fast);

        public final float pcPixelsPerDp;
        public final int label;

        CursorSpeed(float pcPixelsPerDp, int label) {
            this.pcPixelsPerDp = pcPixelsPerDp;
            this.label = label;
        }

        /** Slow → Medium → Fast → Slow: tapping the setting goes to the next one. */
        public CursorSpeed next() {
            return values()[(ordinal() + 1) % values().length];
        }
    }

    private static final String FILE_NAME = "settings";
    private static final String CURSOR_SPEED = "cursor_speed";
    private static final String NATURAL_SCROLLING = "natural_scrolling";
    private static final String KEEP_CONNECTED = "keep_connected";

    private final SharedPreferences preferences;

    public Settings(Context context) {
        preferences = context.getSharedPreferences(FILE_NAME, Context.MODE_PRIVATE);
    }

    public CursorSpeed getCursorSpeed() {
        try {
            return CursorSpeed.valueOf(preferences.getString(CURSOR_SPEED, CursorSpeed.MEDIUM.name()));
        } catch (IllegalArgumentException e) {
            return CursorSpeed.MEDIUM; // an unknown value in the file: back to the default
        }
    }

    public void setCursorSpeed(CursorSpeed speed) {
        preferences.edit().putString(CURSOR_SPEED, speed.name()).apply();
    }

    /** On (default): the page follows the finger, like on a phone screen. */
    public boolean isNaturalScrolling() {
        return preferences.getBoolean(NATURAL_SCROLLING, true);
    }

    public void setNaturalScrolling(boolean on) {
        preferences.edit().putBoolean(NATURAL_SCROLLING, on).apply();
    }

    /** On (default): the connection stays open when the phone screen turns off. */
    public boolean isKeepConnected() {
        return preferences.getBoolean(KEEP_CONNECTED, true);
    }

    public void setKeepConnected(boolean on) {
        preferences.edit().putBoolean(KEEP_CONNECTED, on).apply();
    }
}
