package com.farndone.android.network;

import org.json.JSONException;
import org.json.JSONObject;

/**
 * Writes the JSON messages the phone sends to the PC, and reads the ones the PC sends back
 * (see docs/PROTOCOL.md). Every message is handled here and nowhere else, so a typo can't hide
 * inside a screen.
 *
 * The PC refuses any value out of range. So we keep every number inside the limits here:
 * a fast finger flick can never send a message the PC would refuse.
 */
public final class MessageParser {

    public static final int VERSION = 1;

    // The same limits as the PC (ProtocolLimits.cs)
    static final int MAX_MOVE = 1000;
    static final int MAX_SCROLL = 100;
    static final int MAX_POINTER = 500;
    static final int MAX_DEVICE_NAME = 64;

    // Mouse buttons
    public static final String LEFT = "left";
    public static final String RIGHT = "right";

    // Slide commands
    public static final String SLIDE_NEXT = "next";
    public static final String SLIDE_PREVIOUS = "prev";
    public static final String SLIDE_START = "start";
    public static final String SLIDE_END = "end";
    public static final String SLIDE_BLACK = "black";

    // Media commands
    public static final String MEDIA_VOLUME_UP = "volUp";
    public static final String MEDIA_VOLUME_DOWN = "volDown";
    public static final String MEDIA_MUTE = "mute";
    public static final String MEDIA_PLAY_PAUSE = "playPause";
    public static final String MEDIA_NEXT = "next";
    public static final String MEDIA_PREVIOUS = "prev";

    private MessageParser() {
    }

    /** First pairing, with the 6-digit code shown on the PC. */
    public static String authWithCode(String code, String device) {
        return message("auth").put("code", code).put("device", device).toString();
    }

    /** Reconnection, with the token the PC gave when we paired. */
    public static String authWithToken(String token, String device) {
        return message("auth").put("token", token).put("device", device).toString();
    }

    /** Moves the cursor relative to where it is. */
    public static String move(int dx, int dy) {
        return message("move").put("dx", limit(dx, MAX_MOVE)).put("dy", limit(dy, MAX_MOVE)).toString();
    }

    /** A click (count = 1) or a double click (count = 2). */
    public static String click(String button, int count) {
        return message("click").put("btn", button).put("n", count == 2 ? 2 : 1).toString();
    }

    /** Presses or releases a mouse button (to drag). */
    public static String button(String button, boolean down) {
        return message("btn").put("btn", button).put("down", down).toString();
    }

    /** Turns the mouse wheel. Positive = up. */
    public static String scroll(int steps) {
        return message("scroll").put("dy", limit(steps, MAX_SCROLL)).toString();
    }

    /** The gyroscope laser pointer. */
    public static String pointer(int dx, int dy) {
        return message("ptr").put("dx", limit(dx, MAX_POINTER)).put("dy", limit(dy, MAX_POINTER)).toString();
    }

    /** Shows (true) or hides (false) the red laser dot on the PC. */
    public static String laser(boolean on) {
        return message("laser").put("on", on).toString();
    }

    public static String slide(String command) {
        return message("slide").put("cmd", command).toString();
    }

    public static String media(String command) {
        return message("media").put("cmd", command).toString();
    }

    /** The PC answers with a "pong" carrying the same id: that measures the delay. */
    public static String ping(int id) {
        return message("ping").put("id", id).toString();
    }

    /**
     * The phone name shown on the PC ("Pixel 7"). The PC refuses names that are empty
     * or longer than 64 characters, so we clean it first.
     */
    public static String cleanDeviceName(String name) {
        String clean = name == null ? "" : name.replaceAll("\\p{Cntrl}", "").trim();
        if (clean.length() > MAX_DEVICE_NAME) {
            clean = clean.substring(0, MAX_DEVICE_NAME).trim();
        }
        return clean.isEmpty() ? "Android phone" : clean;
    }

    /**
     * Reads a message from the PC. Returns null if it is not a JSON object of our protocol
     * version: such a message is simply ignored.
     */
    public static JSONObject parse(String text) {
        try {
            JSONObject message = new JSONObject(text);
            return message.optInt("v") == VERSION ? message : null;
        } catch (JSONException e) {
            return null;
        }
    }

    static int limit(int value, int max) {
        return Math.max(-max, Math.min(max, value));
    }

    /** Every message starts with the version and the type. */
    private static Message message(String type) {
        return new Message().put("v", VERSION).put("t", type);
    }

    /**
     * A small wrapper around JSONObject. JSONObject.put() declares a JSONException that can
     * only happen with NaN numbers, which we never send. This keeps the builders above readable.
     */
    private static final class Message {
        private final JSONObject json = new JSONObject();

        Message put(String name, Object value) {
            try {
                json.put(name, value);
            } catch (JSONException e) {
                throw new IllegalArgumentException(e);
            }
            return this;
        }

        @Override
        public String toString() {
            return json.toString();
        }
    }
}