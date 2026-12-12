package com.farndone.android.network;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

public class PairingInputTest {

    @Test
    public void addresses() {
        assertTrue(PairingInput.isValidAddress("192.168.1.42"));
        assertTrue(PairingInput.isValidAddress("10.0.2.2"));
        assertTrue(PairingInput.isValidAddress("fedora.local"));
        assertFalse(PairingInput.isValidAddress(""));
        assertFalse(PairingInput.isValidAddress("999.1.1.1"));
        assertFalse(PairingInput.isValidAddress("192.168.1"));
        assertFalse(PairingInput.isValidAddress("http://192.168.1.42"));
        assertFalse(PairingInput.isValidAddress("my pc"));
    }

    @Test
    public void ports() {
        assertEquals(8765, PairingInput.parsePort("8765"));
        assertEquals(-1, PairingInput.parsePort("0"));
        assertEquals(-1, PairingInput.parsePort("65536"));
        assertEquals(-1, PairingInput.parsePort("87a5"));
        assertEquals(-1, PairingInput.parsePort(""));
    }

    @Test
    public void codes() {
        assertTrue(PairingInput.isValidCode("482913"));
        assertFalse(PairingInput.isValidCode("48291"));
        assertFalse(PairingInput.isValidCode("4829134"));
        assertFalse(PairingInput.isValidCode("48a913"));
    }

    @Test
    public void qrCodeOfTheDesktopApp() {
        // Exactly what MainViewModel.cs puts in the QR code
        PairingInput.Target target = PairingInput.parseQrCode("farndone://192.168.100.114:8765/734399");
        assertNotNull(target);
        assertEquals("192.168.100.114", target.host);
        assertEquals(8765, target.port);
        assertEquals("734399", target.code);
    }

    @Test
    public void otherQrCodesAreRefused() {
        assertNull(PairingInput.parseQrCode("https://example.com"));
        assertNull(PairingInput.parseQrCode("farndone://192.168.1.42/482913"));        // no port
        assertNull(PairingInput.parseQrCode("farndone://192.168.1.42:8765/48291"));    // 5 digits
        assertNull(PairingInput.parseQrCode("farndone://192.168.1.42:8765/"));         // no code
        assertNull(PairingInput.parseQrCode("farndone://999.1.1.1:8765/482913"));      // bad address
        assertNull(PairingInput.parseQrCode("farndone://192.168.1.42:99999/482913"));  // bad port
        assertNull(PairingInput.parseQrCode("not a url at all"));
        assertNull(PairingInput.parseQrCode(null));
    }
}
