package com.deepakganapathi.svaram.ipc;

import com.deepakganapathi.svaram.ipc.ISvaramCallback;

interface ISvaramAccessibilityService {
    boolean insertText(String text);
    String getCurrentPackageName();
    void registerCallback(ISvaramCallback callback);
    void unregisterCallback(ISvaramCallback callback);
    boolean ping();
}
