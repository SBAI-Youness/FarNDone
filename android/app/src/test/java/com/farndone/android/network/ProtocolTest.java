package com.farndone.android.network;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;

import org.json.JSONException;
import org.json.JSONObject;
import org.junit.Test;

/** The messages must be exactly what the PC expects (docs/PROTOCOL.md). */
public class ProtocolTest {

    @Test
    public void everyMessageHasTheVersionAndType() throws JSONException {
        JSONObject ping = new JSONObject(Protocol.ping(7));
        assertEquals(1, ping.getInt("v"));
        assertEquals("ping", ping.getString("t"));
        assertEquals(7, ping.getInt("id"));
    }

    @Test
    public void authWithCode() throws JSONException {
        JSONObject auth = new JSONObject(Protocol.authWithCode("482913", "Pixel 7"));
        assertEquals("auth", auth.getString("t"));
        assertEquals("482913", auth.getString("code"));
        assertEquals("Pixel 7", auth.getString("device"));
        assertFalse(auth.has("token"));
    }

    @Test
    public void authWithToken() throws JSONException {
        JSONObject auth = new JSONObject(Protocol.authWithToken("ab12", "Pixel 7"));
        assertEquals("ab12", auth.getString("token"));
        assertFalse(auth.has("code"));
    }

    @Test
    public void mouseMessages() throws JSONException {
        JSONObject move = new JSONObject(Protocol.move(12, -4));
        assertEquals("move", move.getString("t"));
        assertEquals(12, move.getInt("dx"));
        assertEquals(-4, move.getInt("dy"));

        JSONObject click = new JSONObject(Protocol.click(Protocol.RIGHT, 1));
        assertEquals("right", click.getString("btn"));
        assertEquals(1, click.getInt("n"));

        JSONObject button = new JSONObject(Protocol.button(Protocol.LEFT, true));
        assertEquals("btn", button.getString("t"));
        assertEquals(true, button.getBoolean("down"));

        assertEquals(-3, new JSONObject(Protocol.scroll(-3)).getInt("dy"));
    }

    @Test
    public void laserOnAndOff() throws JSONException {
        JSONObject on = new JSONObject(Protocol.laser(true));
        assertEquals("laser", on.getString("t"));
        assertEquals(true, on.getBoolean("on"));
        assertEquals(false, new JSONObject(Protocol.laser(false)).getBoolean("on"));
    }

    @Test
    public void valuesAreKeptInsideThePcLimits() throws JSONException {
        // The PC refuses anything outside the limits: a fast flick must never be refused
        assertEquals(1000, new JSONObject(Protocol.move(5000, 0)).getInt("dx"));
        assertEquals(-1000, new JSONObject(Protocol.move(0, -5000)).getInt("dy"));
        assertEquals(100, new JSONObject(Protocol.scroll(250)).getInt("dy"));
        assertEquals(-500, new JSONObject(Protocol.pointer(-900, 0)).getInt("dx"));
        // Only 1 or 2 clicks exist
        assertEquals(1, new JSONObject(Protocol.click(Protocol.LEFT, 5)).getInt("n"));
    }

    @Test
    public void slideAndMediaCommands() throws JSONException {
        JSONObject slide = new JSONObject(Protocol.slide(Protocol.SLIDE_BLACK));
        assertEquals("slide", slide.getString("t"));
        assertEquals("black", slide.getString("cmd"));

        JSONObject media = new JSONObject(Protocol.media(Protocol.MEDIA_VOLUME_UP));
        assertEquals("media", media.getString("t"));
        assertEquals("volUp", media.getString("cmd"));

        JSONObject pointer = new JSONObject(Protocol.pointer(3, -2));
        assertEquals("ptr", pointer.getString("t"));
    }

    @Test
    public void deviceNameIsCleaned() {
        assertEquals("Pixel 7", Protocol.cleanDeviceName("  Pixel 7 "));
        assertEquals("Pixel7", Protocol.cleanDeviceName("Pixel\n7"));          // control characters removed
        assertEquals(64, Protocol.cleanDeviceName("x".repeat(100)).length());   // the PC limit
        assertEquals("Android phone", Protocol.cleanDeviceName(""));
        assertEquals("Android phone", Protocol.cleanDeviceName(null));
    }
}
