package com.rdfonseca.iwebclassroom.agent.network

import com.google.gson.Gson
import com.rdfonseca.iwebclassroom.agent.storage.AgentConfiguration
import com.rdfonseca.iwebclassroom.agent.protocol.AgentProfile
import com.rdfonseca.iwebclassroom.agent.protocol.EnrollmentRequest
import com.rdfonseca.iwebclassroom.agent.protocol.EnrollmentResponse
import com.rdfonseca.iwebclassroom.agent.protocol.LessonSessionSummary
import com.rdfonseca.iwebclassroom.agent.protocol.ResolveRoomRequest
import com.rdfonseca.iwebclassroom.agent.protocol.ResolveRoomResponse
import com.rdfonseca.iwebclassroom.agent.protocol.RoamingJoinRequest
import com.rdfonseca.iwebclassroom.agent.protocol.RoamingJoinResponse
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.net.URI

class AgentApi {
    private val gson = Gson()

    suspend fun enroll(
        serverInput: String,
        certificate: ByteArray?,
        request: EnrollmentRequest,
        cloudMode: Boolean
    ): Pair<String, EnrollmentResponse> = withContext(Dispatchers.IO) {
        val serverUrl = normalizeServerUrl(serverInput, cloudMode)
        val client = client(certificate)
        val httpRequest = Request.Builder()
            .url("$serverUrl/api/v1/enrollment")
            .post(gson.toJson(request).toRequestBody(JSON))
            .header("Accept-Language", "pt-PT")
            .build()
        client.newCall(httpRequest).execute().use { response ->
            val body = response.body?.string().orEmpty()
            if (!response.isSuccessful) {
                throw IllegalStateException(readError(body, response.code))
            }
            serverUrl to gson.fromJson(body, EnrollmentResponse::class.java)
        }
    }

    suspend fun profile(configuration: AgentConfiguration): AgentProfile = withContext(Dispatchers.IO) {
        val request = authenticated(configuration, "/api/v1/agent/profile").get().build()
        client(configuration.certificate).newCall(request).execute().use { response ->
            val body = response.body?.string().orEmpty()
            if (!response.isSuccessful) throw IllegalStateException(readError(body, response.code))
            gson.fromJson(body, AgentProfile::class.java)
        }
    }

    suspend fun activeLesson(configuration: AgentConfiguration): LessonSessionSummary? =
        withContext(Dispatchers.IO) {
            val request = authenticated(configuration, "/api/v1/agent/lesson").get().build()
            client(configuration.certificate).newCall(request).execute().use { response ->
                if (response.code == 204 || response.code == 404) return@withContext null
                val body = response.body?.string().orEmpty()
                if (!response.isSuccessful) throw IllegalStateException(readError(body, response.code))
                gson.fromJson(body, LessonSessionSummary::class.java)
            }
        }

    suspend fun resolveRoom(
        configuration: AgentConfiguration,
        code: String,
        studentName: String
    ): ResolveRoomResponse = withContext(Dispatchers.IO) {
        val request = authenticated(configuration, "/api/v1/rooms/resolve")
            .post(gson.toJson(ResolveRoomRequest(code, studentName)).toRequestBody(JSON))
            .build()
        client(configuration.certificate).newCall(request).execute().use { response ->
            val body = response.body?.string().orEmpty()
            if (!response.isSuccessful) throw IllegalStateException(readError(body, response.code))
            gson.fromJson(body, ResolveRoomResponse::class.java)
        }
    }

    suspend fun roam(
        destination: String,
        handoffToken: String,
        cloudMode: Boolean,
        certificate: ByteArray?
    ): Pair<String, RoamingJoinResponse> = withContext(Dispatchers.IO) {
        val serverUrl = normalizeServerUrl(destination, cloudMode)
        val request = Request.Builder()
            .url("$serverUrl/api/v1/rooms/roam")
            .post(gson.toJson(RoamingJoinRequest(handoffToken)).toRequestBody(JSON))
            .header("X-Room-Handoff", handoffToken)
            .header("Accept-Language", "pt-PT")
            .build()
        client(certificate).newCall(request).execute().use { response ->
            val body = response.body?.string().orEmpty()
            if (!response.isSuccessful) throw IllegalStateException(readError(body, response.code))
            serverUrl to gson.fromJson(body, RoamingJoinResponse::class.java)
        }
    }

    fun authenticated(configuration: AgentConfiguration, path: String): Request.Builder =
        Request.Builder()
            .url(configuration.serverUrl + path)
            .header("X-Agent-Id", configuration.agentId)
            .header("X-Agent-Token", configuration.agentToken)
            .header("Accept-Language", "pt-PT")

    fun client(certificate: ByteArray?): OkHttpClient {
        if (certificate == null) {
            return OkHttpClient.Builder().build()
        }
        val tls = CertificateTrust.create(certificate)
        return OkHttpClient.Builder()
            .sslSocketFactory(tls.socketFactory, tls.trustManager)
            .build()
    }

    companion object {
        val JSON = "application/json; charset=utf-8".toMediaType()

        fun normalizeServerUrl(value: String, cloudMode: Boolean = false): String {
            val prepared = value.trim().trimEnd('/').let {
                if (it.contains("://")) it else "https://$it"
            }
            val uri = URI(prepared)
            require(uri.scheme.equals("https", ignoreCase = true)) { "O servidor tem de utilizar HTTPS." }
            require(!uri.host.isNullOrBlank()) { "Indique o endereço do servidor da escola." }
            val port = if (uri.port > 0) uri.port else if (cloudMode) 443 else 7443
            return "https://" + uri.host + ":" + port
        }

        fun normalizeSchoolIdentifier(value: String): String {
            val normalized = value.filter(Char::isDigit)
            require(normalized.length == 9) { "O NIF da escola deve ter 9 algarismos." }
            val sum = normalized.take(8).mapIndexed { index, digit ->
                digit.digitToInt() * (9 - index)
            }.sum()
            val remainder = 11 - sum % 11
            val checkDigit = if (remainder >= 10) 0 else remainder
            require(normalized.last().digitToInt() == checkDigit) { "O NIF da escola não é válido." }
            return normalized
        }

        private fun readError(body: String, status: Int): String =
            runCatching {
                val json = com.google.gson.JsonParser.parseString(body).asJsonObject
                json.get("detail")?.asString ?: json.get("error")?.asString
            }.getOrNull() ?: "O servidor recusou o pedido ($status)."
    }
}
