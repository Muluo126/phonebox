package net.oxog.phonebox.deskpanel

import android.content.Context
import android.graphics.Canvas
import android.util.Log
import android.view.View
import android.webkit.WebView

/** Log the actual drawing canvas once, so the device's compatibility path can be verified. */
class PanelWebView(context: Context, software: Boolean) : WebView(context) {
    private var loggedCanvas = false
    init {
        if (software) setLayerType(View.LAYER_TYPE_SOFTWARE, null)
    }
    override fun onDraw(canvas: Canvas) {
        if (!loggedCanvas) {
            loggedCanvas = true
            Log.i("PhoneBox", "panel canvas: ${if (canvas.isHardwareAccelerated) "hardware" else "software"}; layer=$layerType")
        }
        super.onDraw(canvas)
    }
}
