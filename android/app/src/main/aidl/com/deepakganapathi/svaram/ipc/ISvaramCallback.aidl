package com.deepakganapathi.svaram.ipc;

oneway interface ISvaramCallback {
    void onFocusStateChanged(boolean isFocused, String packageName);
    void onTypingDetected();
}
