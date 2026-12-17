package com.rdfonseca.iwebclassroom.agent.network

import com.google.gson.Gson
import com.google.gson.JsonParser
import com.rdfonseca.iwebclassroom.agent.protocol.ClassroomCommand
import com.rdfonseca.iwebclassroom.agent.storage.AgentConfiguration
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeout
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import java.net.URLEncoder
import java.nio.charset.StandardCharsets
import java.util.Base64
import java.util.Locale
import java.util.concurrent.TimeUnit
import java.util.concurrent.Executors
import java.util.concurrent.ScheduledExecutorService
import java.util.concurrent.atomic.AtomicBoolean

/**
 * SignalR JSON client using the same explicit negotiate + WebSocket flow as the Apple agent.
 * The Java SignalR client accepted negotiation but rejected the Cloud proxy handshake on some
 * Android builds, leaving otherwise valid agents offline.
 */
internal class ClassroomHubConnection(
    private val configuration: AgentConfiguration,
    private val onCommand: (ClassroomCommand) -> Unit,
    private val onScreenFrame: (ByteArray) -> Unit,
    private val onScreenStopped: () -> Unit,
    private val onLessonEnded: (String?) -> Unit,
    private val onDocumentsChanged: (String?) -> Unit = {}
) {
    private val gson = Gson()
    private val connected = AtomicBoolean(false)
    private val handshake = CompletableDeferred<Unit>()
    private val closed = CompletableDeferred<Throwable?>()
    private val client = AgentApi().client(configuration.certificate).newBuilder()
        .pingInterval(20, TimeUnit.SECONDS)
        .readTimeout(0, TimeUnit.MILLISECONDS)
        .build()
    @Volatile private var socket: WebSocket? = null
    @Volatile private var heartbeat: ScheduledExecutorService? = null

    val isConnected: Boolean get() = connected.get()

    suspend fun start() {
        val token = negotiate()
        val encoded = URLEncoder.encode(token, StandardCharsets.UTF_8.toString())
        val webSocketUrl = configuration.serverUrl
            .replaceFirst("https://", "wss://", ignoreCase = true) + "/hubs/classroom?id=$encoded"
        val request = authenticated(Request.Builder().url(webSocketUrl)).build()
        socket = client.newWebSocket(request, Listener())
        withTimeout(30_000) { handshake.await() }
    }

    fun stop() {
        connected.set(false)
        socket?.close(1000, "Agent stopped")
        socket = null
        heartbeat?.shutdownNow()
        heartbeat = null
        client.dispatcher.executorService.shutdown()
        client.connectionPool.evictAll()
    }

    suspend fun awaitClosed(): Throwable? = closed.await()

    fun publishScreenFrame(frame: ByteArray, viewers: List<String>, studentScreen: Boolean): Boolean {
        if (!connected.get() || viewers.isEmpty()) return false
        val payload = mapOf(
            "type" to 1,
            "target" to if (studentScreen) "PublishStudentScreenFrame" else "PublishScreenFrame",
            "arguments" to listOf(Base64.getEncoder().encodeToString(frame), viewers)
        )
        return socket?.send(gson.toJson(payload) + RECORD_SEPARATOR) == true
    }

    fun publishScreenStopped(viewers: List<String>): Boolean {
        if (!connected.get() || viewers.isEmpty()) return false
        val payload = mapOf(
            "type" to 1,
            "target" to "PublishScreenStopped",
            "arguments" to listOf(viewers)
        )
        return socket?.send(gson.toJson(payload) + RECORD_SEPARATOR) == true
    }

    private suspend fun negotiate(): String = withContext(Dispatchers.IO) {
        val request = authenticated(
            Request.Builder()
                .url(configuration.serverUrl + "/hubs/classroom/negotiate?negotiateVersion=1")
                .post(ByteArray(0).toRequestBody(null))
        ).build()
        client.newCall(request).execute().use { response ->
            val body = response.body?.string().orEmpty()
            if (!response.isSuccessful) {
                throw IllegalStateException("SignalR negotiate returned HTTP ${response.code}: $body")
            }
            val json = JsonParser.parseString(body).asJsonObject
            json.get("connectionToken")?.asString
                ?: throw IllegalStateException("SignalR negotiate did not return a connection token.")
        }
    }

    private fun authenticated(builder: Request.Builder): Request.Builder = builder
        .header("X-Agent-Id", configuration.agentId)
        .header("X-Agent-Token", configuration.agentToken)
        .header("Accept-Language", Locale.getDefault().toLanguageTag())

    private inner class Listener : WebSocketListener() {
        override fun onOpen(webSocket: WebSocket, response: Response) {
            webSocket.send(HANDSHAKE)
        }

        override fun onMessage(webSocket: WebSocket, text: String) {
            try {
                SignalRRecords.split(text).forEach { record ->
                    if (!handshake.isCompleted) {
                        val error = SignalRRecords.handshakeError(record)
                        if (error != null) {
                            handshake.completeExceptionally(IllegalStateException(error))
                            webSocket.close(1002, "SignalR handshake rejected")
                            return
                        }
                        connected.set(true)
                        handshake.complete(Unit)
                        startHeartbeat(webSocket)
                    } else {
                        process(record)
                    }
                }
            } catch (error: Throwable) {
                fail(error)
                webSocket.close(1002, "Invalid SignalR payload")
            }
        }

        override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
            connected.set(false)
            heartbeat?.shutdownNow()
            webSocket.close(code, reason)
        }

        override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
            connected.set(false)
            heartbeat?.shutdownNow()
            if (!handshake.isCompleted) {
                handshake.completeExceptionally(
                    IllegalStateException("WebSocket closed before the SignalR handshake ($code).")
                )
            }
            if (!closed.isCompleted) closed.complete(null)
        }

        override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) = fail(t)

        private fun fail(error: Throwable) {
            connected.set(false)
            if (!handshake.isCompleted) handshake.completeExceptionally(error)
            if (!closed.isCompleted) closed.complete(error)
        }
    }

    private fun process(record: String) {
        val message = JsonParser.parseString(record).asJsonObject
        if (message.get("type")?.asInt != 1) return
        val target = message.get("target")?.asString ?: return
        val arguments = message.getAsJsonArray("arguments") ?: return
        when (target) {
            "ReceiveCommand" -> arguments.firstOrNull()?.let {
                onCommand(gson.fromJson(it, ClassroomCommand::class.java))
            }
            "ScreenFrame" -> arguments.firstOrNull()?.asString?.let {
                onScreenFrame(Base64.getDecoder().decode(it))
            }
            "ScreenStopped" -> onScreenStopped()
            "LessonEnded" -> onLessonEnded(arguments.firstOrNull()?.asString)
            "DocumentsChanged" -> onDocumentsChanged(arguments.firstOrNull()?.asString)
        }
    }

    private fun startHeartbeat(webSocket: WebSocket) {
        heartbeat?.shutdownNow()
        heartbeat = Executors.newSingleThreadScheduledExecutor().also { scheduler ->
            scheduler.scheduleAtFixedRate(
                {
                    if (connected.get()) {
                        webSocket.send(PING)
                    }
                },
                10,
                10,
                TimeUnit.SECONDS
            )
        }
    }

    companion object {
        private const val RECORD_SEPARATOR = '\u001e'
        private const val HANDSHAKE = "{\"protocol\":\"json\",\"version\":1}$RECORD_SEPARATOR"
        private const val PING = "{\"type\":6}$RECORD_SEPARATOR"
    }
}

internal object SignalRRecords {
    fun split(payload: String): List<String> =
        payload.split('\u001e').filter(String::isNotBlank)

    fun handshakeError(record: String): String? {
        val value = runCatching { JsonParser.parseString(record).asJsonObject }.getOrNull()
            ?: return "O servidor devolveu uma resposta SignalR inválida."
        return value.get("error")?.asString
    }
}
