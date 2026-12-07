package net.oxog.phonebox.deskpanel

import android.content.Context
import android.net.Uri
import android.util.Log
import android.webkit.JavascriptInterface
import org.json.JSONArray
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.Closeable
import java.io.InputStream
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.ArrayBlockingQueue
import java.util.concurrent.ThreadPoolExecutor
import java.util.concurrent.TimeUnit

/** Loopback-only adapter between Gecko's HTTP stack and the existing pinned AgentLink.
 * Every privileged request needs a per-activity secret. Frames never receive that secret.
 */
internal class EmbeddedPanelServer(
    private val context: Context,
    private val link: AgentLink,
    private val bridge: Any,
    private val key: String,
    private val bootstrap: String,
    private val answered: () -> Unit,
) : Closeable {
    private val preferences = context.getSharedPreferences("embedded-panel", Context.MODE_PRIVATE)
    // localStorage is scoped to the origin, so keep the same port across activity restarts.
    private val listener = ServerSocket().apply {
        reuseAddress = true
        bind(java.net.InetSocketAddress(InetAddress.getByName("127.0.0.1"), preferences.getInt("port", 0)), 16)
    }
    private val origin = "http://127.0.0.1:${listener.localPort}"
    val panelUrl = "$origin/$key/assets/www/index.html"
    private val workers = ThreadPoolExecutor(4, 8, 30, TimeUnit.SECONDS, ArrayBlockingQueue(32))
    private val scripts = ArrayBlockingQueue<String>(256)
    private val sockets = java.util.Collections.synchronizedSet(HashSet<Socket>())
    private val methods = bridge.javaClass.methods.filter { it.isAnnotationPresent(JavascriptInterface::class.java) }.associateBy { it.name }
    private val imagePaths = setOf("/agent/api/art", "/agent/api/controls/radio-logo", "/agent/api/apps/icon",
        "/agent/api/discord/img", "/agent/api/shortcuts/icon", "/agent/api/steam/cover", "/agent/api/wallpaper")
    @Volatile private var closed = false

    init {
        preferences.edit().putInt("port", listener.localPort).apply()
        Thread({
            while (!closed) try {
                val socket = listener.accept()
                sockets.add(socket)
                try { workers.execute { socket.use { serve(it) }; sockets.remove(socket) } }
                catch (_: java.util.concurrent.RejectedExecutionException) { sockets.remove(socket); socket.close() }
            } catch (e: Exception) { if (!closed) Log.w("PhoneBoxGecko", "local listener stopped", e) }
        }, "embedded-panel-http").apply { isDaemon = true }.start()
    }

    fun evaluate(script: String) {
        if (!closed && !scripts.offer(script)) Log.w("PhoneBoxGecko", "panel event queue full")
    }

    private fun line(input: InputStream): String {
        val bytes = java.io.ByteArrayOutputStream()
        while (bytes.size() < 8192) {
            val b = input.read()
            if (b == -1 || b == 10) return bytes.toString("UTF-8").trimEnd('\r')
            bytes.write(b)
        }
        throw java.io.IOException("HTTP line too long")
    }

    private fun serve(socket: Socket) {
        try {
            socket.soTimeout = 25_000
            val input = BufferedInputStream(socket.getInputStream())
            val request = line(input).split(' ')
            if (request.size != 3) return
            val method = request[0]
            val target = request[1]
            val headers = HashMap<String, String>()
            var total = 0
            while (true) {
                val h = line(input)
                if (h.isEmpty()) break
                total += h.length
                require(total <= 32768)
                headers[h.substringBefore(':').lowercase()] = h.substringAfter(':').trim()
            }
            if (headers["host"] != "127.0.0.1:${listener.localPort}" ||
                headers["origin"]?.let { it != origin } == true ||
                headers.containsKey("transfer-encoding")) {
                reply(socket, 403, "text/plain", "Forbidden".byteInputStream()); return
            }
            val path = target.substringBefore('?')
            val authenticated = headers["x-phonebox-embedded"] == key
            when {
                method == "GET" && path.startsWith("/$key/assets/") -> {
                    val asset = Uri.decode(path.removePrefix("/$key/assets/"))
                    if (asset.split('/').any { it == ".." || it.contains('\\') }) {
                        reply(socket, 403, "text/plain", "Forbidden".byteInputStream()); return
                    }
                    val mime = when (asset.substringAfterLast('.')) {
                        "js" -> "text/javascript"
                        "css" -> "text/css"
                        "html" -> "text/html"
                        "svg" -> "image/svg+xml"
                        "ttf" -> "font/ttf"
                        else -> java.net.URLConnection.guessContentTypeFromName(asset) ?: "application/octet-stream"
                    }
                    var data = context.assets.open(asset)
                    if (asset == "www/index.html") {
                        val html = data.bufferedReader().use { it.readText() }
                        data = html.replace("<head>", "<head><script>${bootstrapScript()}</script>").byteInputStream()
                    }
                    reply(socket, 200, mime, data, mapOf("Content-Security-Policy" to "frame-ancestors 'none'"))
                }
                !authenticated && !(method == "GET" && path in imagePaths) ->
                    reply(socket, 403, "text/plain", "Forbidden".byteInputStream())
                method == "POST" && path.startsWith("/__native/") -> {
                    val length = headers["content-length"]?.toIntOrNull() ?: 0
                    require(length in 2..65536)
                    val body = ByteArray(length)
                    var offset = 0
                    while (offset < length) {
                        val n = input.read(body, offset, length - offset)
                        if (n < 0) throw java.io.EOFException()
                        offset += n
                    }
                    val args = JSONArray(String(body, Charsets.UTF_8))
                    val name = path.removePrefix("/__native/")
                    val function = methods[name] ?: throw IllegalArgumentException("Unknown bridge method")
                    require(args.length() == function.parameterTypes.size && args.optString(0) == key)
                    val values = function.parameterTypes.mapIndexed { i, type ->
                        when (type) {
                            String::class.java -> args.getString(i)
                            java.lang.Integer.TYPE -> args.getInt(i)
                            java.lang.Float.TYPE -> args.getDouble(i).toFloat()
                            java.lang.Double.TYPE -> args.getDouble(i)
                            java.lang.Boolean.TYPE -> args.getBoolean(i)
                            else -> throw IllegalArgumentException("Unsupported bridge type")
                        }
                    }.toTypedArray()
                    val value = function.invoke(bridge, *values)
                    val encoded = if (value == null) "null" else if (value is String) JSONObject.quote(value) else value.toString()
                    reply(socket, 200, "application/json", encoded.byteInputStream())
                }
                method == "GET" && path == "/__events" -> {
                    val batch = JSONArray()
                    scripts.poll(15, TimeUnit.SECONDS)?.let { batch.put(it) }
                    repeat(31) { scripts.poll()?.let { batch.put(it) } }
                    reply(socket, 200, "application/json", batch.toString().byteInputStream())
                }
                method in setOf("GET", "POST") && path.startsWith("/agent/") -> {
                    val response = link.request(method, target.removePrefix("/agent"), AgentLink.panelReadTimeout(headers["x-phonebox-timeout"]))
                    if (response.code < 400) answered()
                    val protection = response.headers.filterKeys { it.lowercase() in setOf("content-security-policy", "x-content-type-options") }.toMutableMap()
                    if (protection.keys.none { it.equals("Content-Security-Policy", true) })
                        protection["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox"
                    reply(socket, response.code, response.contentType ?: "application/octet-stream", response.body,
                        protection)
                }
                method == "GET" && path.startsWith("/phoneicons/") -> {
                    val response = PhoneApps.IconHandler(PhoneApps.iconDir(context)).handle(path.removePrefix("/phoneicons/"))
                    reply(socket, response?.statusCode ?: 404, response?.mimeType ?: "text/plain", response?.data ?: "Not found".byteInputStream())
                }
                else -> reply(socket, 404, "text/plain", "Not found".byteInputStream())
            }
        } catch (e: Exception) {
            if (!closed) Log.w("PhoneBoxGecko", "local request failed: ${e.javaClass.simpleName}")
            runCatching { reply(socket, 502, "text/plain", "Request failed".byteInputStream()) }
        }
    }

    private fun reply(socket: Socket, code: Int, mime: String, data: InputStream, extra: Map<String, String> = emptyMap()) {
        data.use {
            val output = socket.getOutputStream()
            val safeCode = if (code in 200..599 && code !in 300..399) code else 502
            val head = StringBuilder("HTTP/1.1 $safeCode Response\r\nConnection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Type: ${mime.replace("\r", "").replace("\n", "")}\r\n")
            extra.forEach { (k, v) -> if ('\r' !in v && '\n' !in v) head.append("$k: $v\r\n") }
            output.write(head.append("\r\n").toString().toByteArray())
            it.copyTo(output)
            output.flush()
        }
    }

    private fun bootstrapScript(): String {
        val names = JSONArray(methods.keys.sorted()).toString()
        return """
            if (window.top === window) {
              $bootstrap
              window.__phoneboxEmbedded = true;
              const nativeFetch = window.fetch.bind(window);
              window.fetch = (input, options) => {
                const url = new URL(typeof input === 'string' ? input : input.url, location.href);
                if (url.origin !== location.origin) return nativeFetch(input, options);
                const opts = Object.assign({}, options || {});
                opts.headers = new Headers(opts.headers || (input instanceof Request ? input.headers : {}));
                opts.headers.set('X-PhoneBox-Embedded', window.__phoneboxKey);
                return nativeFetch(input, opts);
              };
              window.Android = {};
              $names.forEach(name => {
                window.Android[name] = (...args) => {
                  const xhr = new XMLHttpRequest();
                  xhr.open('POST', '/__native/' + name, false);
                  xhr.setRequestHeader('X-PhoneBox-Embedded', window.__phoneboxKey);
                  xhr.send(JSON.stringify(args));
                  if (xhr.status !== 200) throw new Error('Native bridge failed: ' + name);
                  return JSON.parse(xhr.responseText);
                };
              });
              (async function events() {
                for (;;) {
                  try {
                    const response = await window.fetch('/__events');
                    for (const script of await response.json()) (0, eval)(script);
                  } catch (_) { await new Promise(resolve => setTimeout(resolve, 1000)); }
                }
              })();
            }
        """.trimIndent()
    }

    override fun close() {
        closed = true
        listener.close()
        synchronized(sockets) { sockets.forEach { runCatching { it.close() } }; sockets.clear() }
        workers.shutdownNow()
        scripts.clear()
    }
}
