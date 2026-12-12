package com.farndone.android.network;

import java.net.URI;
import java.net.URISyntaxException;
import java.util.regex.Pattern;

/**
 * Checks what the user typed (or what the QR code contains) BEFORE anything is sent,
 * so a mistake gets a clear message on the phone instead of a refusal from the PC.
 */
public final class PairingInput {

    public static final int DEFAULT_PORT = 8765;

    // 4 numbers from 0 to 255 separated by dots, like 192.168.1.42
    private static final Pattern IPV4 = Pattern.compile(
            "((25[0-5]|2[0-4]\\d|1\\d\\d|[1-9]?\\d)\\.){3}(25[0-5]|2[0-4]\\d|1\\d\\d|[1-9]?\\d)");
    // A computer name, like fedora.local
    private static final Pattern HOST_NAME = Pattern.compile("[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\\.[A-Za-z0-9-]+)*");
    private static final Pattern CODE = Pattern.compile("\\d{6}");

    private PairingInput() {
    }

    /** What is needed to pair: where the PC is, and the code it shows. */
    public static final class Target {
        public final String host;
        public final int port;
        public final String code;

        Target(String host, int port, String code) {
            this.host = host;
            this.port = port;
            this.code = code;
        }
    }

    public static boolean isValidAddress(String address) {
        if (address == null || address.isEmpty() || address.length() > 253) {
            return false;
        }
        // Only digits and dots = it must be a real IP address (so "999.1.1.1" is refused)
        if (address.matches("[\\d.]+")) {
            return IPV4.matcher(address).matches();
        }
        return HOST_NAME.matcher(address).matches();
    }

    /** The port as a number, or -1 if it is not a number from 1 to 65535. */
    public static int parsePort(String text) {
        if (text == null || !text.matches("\\d{1,5}")) {
            return -1;
        }
        int port = Integer.parseInt(text);
        return port >= 1 && port <= 65535 ? port : -1;
    }

    public static boolean isValidCode(String code) {
        return code != null && CODE.matcher(code).matches();
    }

    /**
     * Reads the QR code shown by the PC: farndone://192.168.1.42:8765/482913
     * Returns null for anything else (another app's QR code, a web link...).
     */
    public static Target parseQrCode(String text) {
        if (text == null || !text.startsWith("farndone://")) {
            return null;
        }
        try {
            URI uri = new URI(text);
            String host = uri.getHost();
            int port = uri.getPort();
            String path = uri.getPath();
            String code = path != null && path.startsWith("/") ? path.substring(1) : null;

            if (!isValidAddress(host) || port < 1 || port > 65535 || !isValidCode(code)) {
                return null;
            }
            return new Target(host, port, code);
        } catch (URISyntaxException e) {
            return null;
        }
    }
}
