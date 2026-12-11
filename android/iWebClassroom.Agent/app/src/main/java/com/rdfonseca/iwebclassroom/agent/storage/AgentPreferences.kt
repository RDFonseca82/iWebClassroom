package com.rdfonseca.iwebclassroom.agent.storage

import android.content.Context
import android.provider.Settings
import android.util.Base64
import java.nio.ByteBuffer
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

data class AgentConfiguration(
    val serverUrl: String,
    val displayName: String,
    val agentId: String,
    val agentToken: String,
    val certificate: ByteArray?,
    val connectionMode: String = "local",
    val schoolIdentifier: String? = null
)

class AgentPreferences(private val context: Context) {
    private val preferences = context.getSharedPreferences("iwebclassroom-agent", Context.MODE_PRIVATE)
    private val secureField = SecureField()

    fun machineId(): String =
        "android-" + Settings.Secure.getString(context.contentResolver, Settings.Secure.ANDROID_ID)

    fun load(): AgentConfiguration? {
        val serverUrl = preferences.getString("server_url", null) ?: return null
        val displayName = preferences.getString("display_name", null) ?: return null
        val agentId = preferences.getString("agent_id", null) ?: return null
        val encryptedToken = preferences.getString("agent_token", null) ?: return null
        val encodedCertificate = preferences.getString("certificate", null)
        return runCatching {
            AgentConfiguration(
                serverUrl,
                displayName,
                agentId,
                secureField.decrypt(encryptedToken),
                encodedCertificate?.let { Base64.decode(it, Base64.NO_WRAP) },
                preferences.getString("connection_mode", "local") ?: "local",
                preferences.getString("school_identifier", null)
            )
        }.getOrNull()
    }

    fun importedCertificate(): ByteArray? =
        preferences.getString("pending_certificate", null)
            ?.let { Base64.decode(it, Base64.NO_WRAP) }

    fun saveImportedCertificate(certificate: ByteArray) {
        preferences.edit()
            .putString("pending_certificate", Base64.encodeToString(certificate, Base64.NO_WRAP))
            .apply()
    }

    fun save(configuration: AgentConfiguration) {
        val editor = preferences.edit()
            .putString("server_url", configuration.serverUrl)
            .putString("display_name", configuration.displayName)
            .putString("agent_id", configuration.agentId)
            .putString("agent_token", secureField.encrypt(configuration.agentToken))
            .putString("connection_mode", configuration.connectionMode)
            .putString("school_identifier", configuration.schoolIdentifier)
            .remove("pending_certificate")
        if (configuration.certificate == null) {
            editor.remove("certificate")
        } else {
            editor.putString("certificate", Base64.encodeToString(configuration.certificate, Base64.NO_WRAP))
        }
        editor.apply()
    }

    fun clear() {
        preferences.edit().clear().apply()
    }

    private class SecureField {
        private val alias = "iwebclassroom-agent-token"
        private val keyStore = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }

        private fun key(): SecretKey {
            (keyStore.getKey(alias, null) as? SecretKey)?.let { return it }
            return KeyGenerator.getInstance("AES", "AndroidKeyStore").run {
                init(
                    android.security.keystore.KeyGenParameterSpec.Builder(
                        alias,
                        android.security.keystore.KeyProperties.PURPOSE_ENCRYPT or
                            android.security.keystore.KeyProperties.PURPOSE_DECRYPT
                    )
                        .setBlockModes(android.security.keystore.KeyProperties.BLOCK_MODE_GCM)
                        .setEncryptionPaddings(android.security.keystore.KeyProperties.ENCRYPTION_PADDING_NONE)
                        .build()
                )
                generateKey()
            }
        }

        fun encrypt(value: String): String {
            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.ENCRYPT_MODE, key())
            val encrypted = cipher.doFinal(value.toByteArray(Charsets.UTF_8))
            val buffer = ByteBuffer.allocate(4 + cipher.iv.size + encrypted.size)
                .putInt(cipher.iv.size)
                .put(cipher.iv)
                .put(encrypted)
            return Base64.encodeToString(buffer.array(), Base64.NO_WRAP)
        }

        fun decrypt(value: String): String {
            val buffer = ByteBuffer.wrap(Base64.decode(value, Base64.NO_WRAP))
            val iv = ByteArray(buffer.int).also(buffer::get)
            val encrypted = ByteArray(buffer.remaining()).also(buffer::get)
            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, iv))
            return cipher.doFinal(encrypted).toString(Charsets.UTF_8)
        }
    }
}
