package net.oxog.phonebox.deskpanel

import android.util.Log
import android.view.View
import android.webkit.ValueCallback
import org.mozilla.geckoview.GeckoRuntime
import org.mozilla.geckoview.GeckoRuntimeSettings
import org.mozilla.geckoview.GeckoResult
import org.mozilla.geckoview.AllowOrDeny
import org.mozilla.geckoview.GeckoSession
import org.mozilla.geckoview.GeckoView

/** Gecko is packaged in the APK, so no vendor WebView or Play services are used. */
object EmbeddedPanelFactory {
    private var runtime: GeckoRuntime? = null

    fun create(activity: MainActivity, link: AgentLink, bridge: Any, key: String, bootstrap: String, answered: () -> Unit): PanelSurface {
        val server = EmbeddedPanelServer(activity, link, bridge, key, bootstrap, answered)
        val engine = runtime ?: GeckoRuntime.create(activity.applicationContext,
            GeckoRuntimeSettings.Builder().consoleOutput(true)
                .allowInsecureConnections(GeckoRuntimeSettings.ALLOW_ALL).build()).also { runtime = it }
        val session = GeckoSession()
        // External pages belong in sandboxed widgets, never in the privileged main document.
        session.navigationDelegate = object : GeckoSession.NavigationDelegate {
            override fun onLoadRequest(session: GeckoSession, request: GeckoSession.NavigationDelegate.LoadRequest): GeckoResult<AllowOrDeny> =
                GeckoResult.fromValue(if (request.uri == server.panelUrl) AllowOrDeny.ALLOW else AllowOrDeny.DENY)
        }
        session.progressDelegate = object : GeckoSession.ProgressDelegate {
            override fun onPageStop(session: GeckoSession, success: Boolean) {
                Log.i("PhoneBoxGecko", "page loaded: $success")
            }
        }
        session.open(engine)
        val gecko = GeckoView(activity)
        gecko.setSession(session)
        activity.setContentView(gecko)
        return object : PanelSurface {
            override val view: View get() = gecko
            override fun loadUrl(url: String) = session.loadUri(server.panelUrl)
            override fun reload() = session.reload()
            override fun evaluateJavascript(script: String, callback: ValueCallback<String>?) {
                check(callback == null) { "Embedded panels do not migrate system WebView storage" }
                server.evaluate(script)
            }
            override fun onResume() = session.setActive(true)
            override fun onPause() = session.setActive(false)
            override fun destroy() { session.close(); server.close() }
        }
    }
}
