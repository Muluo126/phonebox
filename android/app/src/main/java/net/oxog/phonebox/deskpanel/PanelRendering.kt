package net.oxog.phonebox.deskpanel

/** Avoid the GPU drawing path implicated by the Huawei P9 overnight WebView ANR.
 * The captured main thread and RenderThread wait in Chromium frame submission on Android 8 / Mali-T880.
 * Keep the workaround limited to that legacy hardware; other devices and Gecko keep their own rendering.
 */
object PanelRendering {
    fun software(manufacturer: String, hardware: String, sdk: Int): Boolean =
        manufacturer.equals("HUAWEI", ignoreCase = true) &&
            hardware.equals("hi3650", ignoreCase = true) && sdk in 21..27
}
