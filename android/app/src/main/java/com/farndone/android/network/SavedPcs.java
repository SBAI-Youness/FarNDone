package com.farndone.android.network;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

/**
 * The PCs this phone is paired with, kept in a small private file (SharedPreferences).
 * The most recent PC is first in the list: it is the one we reconnect to automatically.
 *
 * The tokens are passwords for the PCs, so this file is excluded from Android backups
 * (see res/xml/backup_rules.xml and data_extraction_rules.xml).
 */
public final class SavedPcs {

    public static final String FILE_NAME = "saved_pcs";
    private static final String KEY_LIST = "list";

    private final SharedPreferences preferences;

    public SavedPcs(Context context) {
        // MODE_PRIVATE: only this app can read the file
        preferences = context.getSharedPreferences(FILE_NAME, Context.MODE_PRIVATE);
    }

    public List<SavedPc> all() {
        List<SavedPc> pcs = new ArrayList<>();
        try {
            JSONArray list = new JSONArray(preferences.getString(KEY_LIST, "[]"));
            for (int i = 0; i < list.length(); i++) {
                JSONObject pc = list.getJSONObject(i);
                pcs.add(new SavedPc(pc.getString("name"), pc.getString("host"),
                        pc.getInt("port"), pc.getString("token")));
            }
        } catch (JSONException e) {
            // A broken file: we start again with an empty list instead of crashing
            return new ArrayList<>();
        }
        return pcs;
    }

    /** The PC used last, or null if there is none. */
    public SavedPc mostRecent() {
        List<SavedPc> pcs = all();
        return pcs.isEmpty() ? null : pcs.get(0);
    }

    /** The saved PC at this address, or null. */
    public SavedPc find(String host, int port) {
        for (SavedPc pc : all()) {
            if (pc.isSameAddress(host, port)) {
                return pc;
            }
        }
        return null;
    }

    /** Saves (or updates) a PC and puts it first. */
    public void save(SavedPc newPc) {
        List<SavedPc> pcs = all();
        pcs.removeIf(pc -> pc.isSameAddress(newPc.host, newPc.port));
        pcs.add(0, newPc);
        write(pcs);
    }

    /** Puts an existing PC first (it was just used). */
    public void markUsed(String host, int port) {
        SavedPc pc = find(host, port);
        if (pc != null) {
            save(pc);
        }
    }

    public void remove(String host, int port) {
        List<SavedPc> pcs = all();
        pcs.removeIf(pc -> pc.isSameAddress(host, port));
        write(pcs);
    }

    private void write(List<SavedPc> pcs) {
        JSONArray list = new JSONArray();
        try {
            for (SavedPc pc : pcs) {
                list.put(new JSONObject()
                        .put("name", pc.name)
                        .put("host", pc.host)
                        .put("port", pc.port)
                        .put("token", pc.token));
            }
        } catch (JSONException e) {
            throw new IllegalStateException(e);
        }
        preferences.edit().putString(KEY_LIST, list.toString()).apply();
    }
}
