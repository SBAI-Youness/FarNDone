package com.farndone.android.network;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;

import org.json.JSONException;
import org.json.JSONObject;
import org.junit.Test;

/** The messages must be exactly what the PC expects (docs/PROTOCOL.md). */
public class MessageParserTest {

    @Test
    public void everyMessageHasTheVersionAndType() throws JSONException {
        JSONObject ping = new JSONObject(MessageParser.ping(7));
        assertEquals(1, ping.getInt("v"));
        assertEquals("ping", ping.getString("t"));
        assertEquals(7, ping.getInt("id"));
    }

    @Test
    public void authWithCode() throws JSONException {
        JSONObject auth = new JSONObject(MessageParser.authWithCode("482913", "Pixel 7"));
        assertEquals("auth", auth.getString("t"));
        assertEquals("482913", auth.getString("code"));
        assertEquals("Pixel 7", auth.getString("device"));
        assertFalse(auth.has("token"));
    }

    @Test
    public void authWithToken() throws JSONException {
        JSONObject auth = new JSONObject(MessageParser.authWithToken("ab12", "Pixel 7"));
        assertEquals("ab12", auth.getString("token"));
        assertFalse(auth.has("code"));
    }

    @Test
    public void mouseMessages() throws JSONException {
        JSONObject move = new JSONObject(MessageParser.move(12, -4));
        assertEquals("move", move.getString("t"));
        assertEquals(12, move.getInt("dx"));
        assertEquals(-4, move.getInt("dy"));

        JSONObject click = new JSONObject(MessageParser.click(MessageParser.RIGHT, 1));
        assertEquals("right", click.getString("btn"));
        assertEquals(1, click.getInt("n"));

        JSONObject button = new JSONObject(MessageParser.button(MessageParser.LEFT, true));
        assertEquals("btn", button.getString("t"));
        assertEquals(true, button.getBoolean("down"));

        assertEquals(-3, new JSONObject(MessageParser.scroll(-3)).getInt("dy"));
    }

    @Test
    public void laserOnAndOff() throws JSONException {
        JSONObject on = new JSONObject(MessageParser.laser(true));
        assertEquals("laser", on.getString("t"));
        assertEquals(true, on.getBoolean("on"));
        assertEquals(false, new JSONObject(MessageParser.laser(false)).getBoolean("on"));
    }

    @Test
    public void valuesAreKeptInsideThePcLimits() throws JSONException {
        // The PC refuses anything outside the limits: a fast flick must never be refused
        assertEquals(1000, new JSONObject(MessageParser.move(5000, 0)).getInt("dx"));
        assertEquals(-1000, new JSONObject(MessageParser.move(0, -5000)).getInt("dy"));
        assertEquals(100, new JSONObject(MessageParser.scroll(250)).getInt("dy"));
        assertEquals(-500, new JSONObject(MessageParser.pointer(-900, 0)).getInt("dx"));
        // Only 1 or 2 clicks exist
        assertEquals(1, new JSONObject(MessageParser.click(MessageParser.LEFT, 5)).getInt("n"));
    }

    @Test
    public void slideAndMediaCommands() throws JSONException {
        JSONObject slide = new JSONObject(MessageParser.slide(MessageParser.SLIDE_BLACK));
        assertEquals("slide", slide.getString("t"));
        assertEquals("black", slide.getString("cmd"));

        JSONObject media = new JSONObject(MessageParser.media(MessageParser.MEDIA_VOLUME_UP));
        assertEquals("media", media.getString("t"));
        assertEquals("volUp", media.getString("cmd"));

        JSONObject pointer = new JSONObject(MessageParser.pointer(3, -2));
        assertEquals("ptr", pointer.getString("t"));
    }

    @Test
    public void deviceNameIsCleaned() {
        assertEquals("Pixel 7", MessageParser.cleanDeviceName("  Pixel 7 "));
        assertEquals("Pixel7", MessageParser.cleanDeviceName("Pixel\n7"));          // control characters removed
        assertEquals(64, MessageParser.cleanDeviceName("x".repeat(100)).length());   // the PC limit
        assertEquals("Android phone", MessageParser.cleanDeviceName(""));
        assertEquals("Android phone", MessageParser.cleanDeviceName(null));
    }

    @Test
    public void readsAMessageFromThePc() {
        JSONObject state = MessageParser.parse("{\"v\":1,\"t\":\"state\",\"volume\":40,\"muted\":false}");
        assertNotNull(state);
        assertEquals("state", state.optString("t"));
        assertEquals(40, state.optInt("volume"));
    }

    @Test
    public void ignoresWhatIsNotOurProtocol() {
        assertNull(MessageParser.parse("not json"));
        assertNull(MessageParser.parse("[1, 2]"));
        assertNull(MessageParser.parse("{\"t\":\"state\"}"));          // no version
        assertNull(MessageParser.parse("{\"v\":2,\"t\":\"state\"}"));  // a future version
    }
}
