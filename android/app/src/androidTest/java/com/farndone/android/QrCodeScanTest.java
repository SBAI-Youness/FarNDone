package com.farndone.android;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNotNull;

import android.graphics.Bitmap;
import android.graphics.BitmapFactory;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;

import com.farndone.android.network.PairingInput;
import com.google.android.gms.tasks.Tasks;
import com.google.mlkit.vision.barcode.BarcodeScanner;
import com.google.mlkit.vision.barcode.BarcodeScannerOptions;
import com.google.mlkit.vision.barcode.BarcodeScanning;
import com.google.mlkit.vision.barcode.common.Barcode;
import com.google.mlkit.vision.common.InputImage;

import org.junit.Test;
import org.junit.runner.RunWith;

import java.io.InputStream;
import java.util.List;
import java.util.concurrent.TimeUnit;

/**
 * Runs ON THE PHONE (./gradlew connectedDebugAndroidTest).
 *
 * desktop_window.png is a real screenshot of the FarNDone desktop window. The phone's ML Kit
 * (the same one the scanner screen uses) must find the QR code in it, and our parser must
 * understand it. This proves the PC and the phone agree on the QR code, without a camera.
 */
@RunWith(AndroidJUnit4.class)
public class QrCodeScanTest {

    // What the window showed as text, next to the QR code, when the screenshot was taken
    private static final String SHOWN_IN_THE_WINDOW = "farndone://192.168.100.114:8765/636204";

    @Test
    public void readsTheQrCodeOfTheDesktopWindow() throws Exception {
        Bitmap screenshot;
        // getContext() = the test APK, where the screenshot is stored
        try (InputStream file = InstrumentationRegistry.getInstrumentation().getContext()
                .getAssets().open("desktop_window.png")) {
            screenshot = BitmapFactory.decodeStream(file);
        }

        BarcodeScanner scanner = BarcodeScanning.getClient(
                new BarcodeScannerOptions.Builder().setBarcodeFormats(Barcode.FORMAT_QR_CODE).build());
        // Tasks.await waits for ML Kit's answer (allowed here: tests do not run on the main thread)
        List<Barcode> codes = Tasks.await(scanner.process(InputImage.fromBitmap(screenshot, 0)), 20, TimeUnit.SECONDS);
        scanner.close();

        assertEquals(1, codes.size());
        String text = codes.get(0).getRawValue();
        assertEquals(SHOWN_IN_THE_WINDOW, text);

        PairingInput.Target target = PairingInput.parseQrCode(text);
        assertNotNull(target);
        assertEquals("192.168.100.114", target.host);
        assertEquals(8765, target.port);
        assertEquals("636204", target.code);
    }
}
