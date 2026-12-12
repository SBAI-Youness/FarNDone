package com.farndone.android.network;

/** A PC this phone is paired with. The token is its "password" to reconnect without a code. */
public final class SavedPc {

    public final String name;
    public final String host;
    public final int port;
    public final String token;

    public SavedPc(String name, String host, int port, String token) {
        this.name = name;
        this.host = host;
        this.port = port;
        this.token = token;
    }

    /** Same PC = same address and port (the name can change, the address is what we connect to). */
    public boolean isSameAddress(String otherHost, int otherPort) {
        return host.equals(otherHost) && port == otherPort;
    }
}
