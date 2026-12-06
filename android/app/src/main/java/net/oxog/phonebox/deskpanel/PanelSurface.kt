package net.oxog.phonebox.deskpanel

import android.view.View
import android.webkit.ValueCallback
import android.webkit.WebView

/** The activity's small browser surface; each build supplies its own rendering engine. */
interface PanelSurface {
    val view: View
    fun loadUrl(url: String)
    fun reload()
    fun evaluateJavascript(script: String, callback: ValueCallback<String>?)
    fun onResume()
    fun onPause()
    fun destroy()
}

class SystemPanelSurface(private val web: WebView) : PanelSurface {
    override val view: View get() = web
    override fun loadUrl(url: String) = web.loadUrl(url)
    override fun reload() = web.reload()
    override fun evaluateJavascript(script: String, callback: ValueCallback<String>?) = web.evaluateJavascript(script, callback)
    override fun onResume() = web.onResume()
    override fun onPause() = web.onPause()
    override fun destroy() = web.destroy()
}
