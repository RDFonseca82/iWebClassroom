package com.rdfonseca.iwebclassroom.agent.network

import java.io.ByteArrayInputStream
import java.security.KeyStore
import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocketFactory
import javax.net.ssl.TrustManagerFactory
import javax.net.ssl.X509TrustManager

data class TlsConfiguration(
    val socketFactory: SSLSocketFactory,
    val trustManager: X509TrustManager
)

object CertificateTrust {
    fun validate(certificateBytes: ByteArray): X509Certificate {
        val certificate = CertificateFactory.getInstance("X.509")
            .generateCertificate(ByteArrayInputStream(certificateBytes)) as X509Certificate
        certificate.checkValidity()
        require(certificate.basicConstraints >= 0) { "O ficheiro selecionado não é um certificado de autoridade." }
        require(certificate.subjectX500Principal.name.contains("iWebClassroom", ignoreCase = true)) {
            "O certificado não pertence ao iWebClassroom."
        }
        return certificate
    }

    fun create(certificateBytes: ByteArray): TlsConfiguration {
        val certificate = validate(certificateBytes)
        val keyStore = KeyStore.getInstance(KeyStore.getDefaultType()).apply {
            load(null)
            setCertificateEntry("iwebclassroom-school", certificate)
        }
        val factory = TrustManagerFactory.getInstance(TrustManagerFactory.getDefaultAlgorithm()).apply {
            init(keyStore)
        }
        val trustManager = factory.trustManagers.filterIsInstance<X509TrustManager>().single()
        val context = SSLContext.getInstance("TLS").apply {
            init(null, arrayOf(trustManager), null)
        }
        return TlsConfiguration(context.socketFactory, trustManager)
    }
}
