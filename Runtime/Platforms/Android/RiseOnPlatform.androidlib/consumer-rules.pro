# Unity reaches these Java members and the proxy callbacks by name through JNI.
-keep class com.riseon.platform.PlatformBridge { public static *; }
-keep interface com.riseon.platform.PlatformBridge$Listener { *; }
-keep class com.riseon.platform.PlayerVisibility { public static *; }
-keep interface com.riseon.platform.PlayerVisibility$Listener { *; }
