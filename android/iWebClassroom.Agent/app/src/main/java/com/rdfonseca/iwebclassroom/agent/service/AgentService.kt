package com.rdfonseca.iwebclassroom.agent.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import com.microsoft.signalr.HubConnection
import com.microsoft.signalr.HubConnectionBuilder
import com.microsoft.signalr.HubConnectionState
import com.microsoft.signalr.TransportEnum
import com.rdfonseca.iwebclassroom.agent.MainActivity
import com.rdfonseca.iwebclassroom.agent.R
import com.rdfonseca.iwebclassroom.agent.storage.AgentConfiguration
import com.rdfonseca.iwebclassroom.agent.storage.AgentPreferences
import com.rdfonseca.iwebclassroom.agent.network.AgentApi
import com.rdfonseca.iwebclassroom.agent.network.CertificateTrust
import com.rdfonseca.iwebclassroom.agent.protocol.ClassroomCommand
import com.rdfonseca.iwebclassroom.agent.protocol.CommandKind
import com.rdfonseca.iwebclassroom.agent.runtime.AgentRuntime
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.util.concurrent.TimeUnit

class AgentService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var connection: HubConnection? = null
    private var connectionJob: Job? = null

    override fun onCreate() {
        super.onCreate()
        createChannels()
        startForeground(ONGOING_ID, ongoingNotification("A iniciar…"))
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_RECONNECT) {
            AgentRuntime.update { it.copy(connected = false, status = "A reconectar…") }
            updateOngoingNotification("A reconectar…")
            val previous = connectionJob
            previous?.cancel()
            connectionJob = scope.launch {
                previous?.join()
                connectionLoop()
            }
        } else if (connectionJob?.isActive != true) {
            connectionJob = scope.launch { connectionLoop() }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        connectionJob?.cancel()
        connection?.stop()
        AgentRuntime.update { it.copy(connected = false, status = "Serviço parado") }
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private suspend fun connectionLoop() {
        while (scope.isActive) {
            val configuration = AgentPreferences(this).load()
            if (configuration == null) {
                AgentRuntime.reset()
                stopSelf()
                return
            }

            try {
                AgentRuntime.update { it.copy(configured = true, status = "A validar o dispositivo…") }
                val profile = AgentApi().profile(configuration)
                if (configuration.connectionMode.equals("cloud", ignoreCase = true) && !profile.isApproved) {
                    AgentRuntime.update {
                        it.copy(
                            configured = true,
                            connected = false,
                            status = "A aguardar aprovação do administrador da escola",
                            profile = profile
                        )
                    }
                    updateOngoingNotification("A aguardar aprovação da escola")
                    delay(10_000)
                    continue
                }
                AgentRuntime.update { it.copy(profile = profile, status = "A ligar ao servidor…") }
                connection = createConnection(configuration).also { hub ->
                    configureHandlers(hub)
                    hub.start().blockingAwait()
                }
                AgentRuntime.update {
                    it.copy(configured = true, connected = true, status = "Ligado", profile = profile)
                }
                updateOngoingNotification("Ligado a " + profile.classroomId)
                while (scope.isActive && connection?.connectionState == HubConnectionState.CONNECTED) {
                    delay(2_000)
                }
            } catch (exception: Exception) {
                AgentRuntime.update {
                    it.copy(connected = false, status = ConnectionDiagnostics.userMessage(exception))
                }
                updateOngoingNotification("A tentar restabelecer ligação")
            } finally {
                runCatching { connection?.stop()?.blockingAwait() }
                connection = null
            }
            delay(5_000)
        }
    }

    private fun createConnection(configuration: AgentConfiguration): HubConnection {
        val builder = HubConnectionBuilder.create(configuration.serverUrl + "/hubs/classroom")
            .withHeader("X-Agent-Id", configuration.agentId)
            .withHeader("X-Agent-Token", configuration.agentToken)
            .withHandshakeResponseTimeout(30_000L)
        if (SignalRConnectionPolicy.usesDirectWebSocket(configuration.connectionMode)) {
            builder
                .withTransport(TransportEnum.WEBSOCKETS)
                .shouldSkipNegotiate(true)
        }
        val tls = configuration.certificate?.let(CertificateTrust::create)
        builder.setHttpClientBuilderCallback { http ->
            http.pingInterval(20, TimeUnit.SECONDS)
            tls?.let {
                http.sslSocketFactory(tls.socketFactory, tls.trustManager)
            }
        }
        return builder.build()
    }

    private fun configureHandlers(hub: HubConnection) {
        hub.on("ReceiveCommand", { command: ClassroomCommand -> handle(command) }, ClassroomCommand::class.java)
        hub.on("ScreenFrame", { frame: ByteArray ->
            AgentRuntime.update { it.copy(screenFrame = frame, blackout = false) }
        }, ByteArray::class.java)
        hub.on("ScreenStopped", {
            AgentRuntime.update { it.copy(screenFrame = null) }
        })
        hub.on("LessonEnded", { _: String? ->
            AgentRuntime.update {
                it.copy(message = null, blackout = false, screenFrame = null, captureRequested = false)
            }
        }, String::class.java)
    }

    private fun handle(command: ClassroomCommand) {
        when (command.kind) {
            CommandKind.SHOW_MESSAGE -> {
                val message = command.payload.asJsonObject.get("message")?.asString ?: return
                AgentRuntime.update { it.copy(message = message) }
                notifyCommand("Mensagem do professor", message)
            }
            CommandKind.LAUNCH_APPLICATION -> launchApplication(
                command.payload.asJsonObject.get("packageName")?.asString
                    ?: command.payload.asJsonObject.get("applicationId")?.asString
            )
            CommandKind.START_BLACKOUT ->
                AgentRuntime.update { it.copy(blackout = true, screenFrame = null) }
            CommandKind.STOP_BLACKOUT ->
                AgentRuntime.update { it.copy(blackout = false) }
            CommandKind.START_SCREEN_SHARE, CommandKind.START_STUDENT_VIEW -> {
                AgentRuntime.update {
                    it.copy(
                        captureRequested = true,
                        message = "O professor pediu a partilha do ecrã. Abra a aplicação para autorizar."
                    )
                }
                notifyCommand("Autorização necessária", "Abra o iWebClassroom para autorizar a partilha do ecrã.")
            }
            CommandKind.STOP_SCREEN_SHARE, CommandKind.STOP_STUDENT_VIEW ->
                AgentRuntime.update { it.copy(captureRequested = false) }
            CommandKind.STOP_MEDIA ->
                AgentRuntime.update { it.copy(screenFrame = null) }
        }
    }

    private fun launchApplication(packageName: String?) {
        if (packageName.isNullOrBlank()) return
        packageManager.getLaunchIntentForPackage(packageName)?.let {
            it.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            startActivity(it)
        }
    }

    private fun createChannels() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) return
        val manager = getSystemService(NotificationManager::class.java)
        manager.createNotificationChannel(
            NotificationChannel(ONGOING_CHANNEL, "Ligação à sala", NotificationManager.IMPORTANCE_LOW)
        )
        manager.createNotificationChannel(
            NotificationChannel(COMMAND_CHANNEL, "Comandos do professor", NotificationManager.IMPORTANCE_HIGH)
        )
    }

    private fun ongoingNotification(text: String): Notification {
        val pendingIntent = PendingIntent.getActivity(
            this,
            0,
            Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )
        return NotificationCompat.Builder(this, ONGOING_CHANNEL)
            .setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(getString(R.string.app_name))
            .setContentText(text)
            .setContentIntent(pendingIntent)
            .setOngoing(true)
            .build()
    }

    private fun updateOngoingNotification(text: String) {
        getSystemService(NotificationManager::class.java).notify(ONGOING_ID, ongoingNotification(text))
    }

    private fun notifyCommand(title: String, text: String) {
        val pendingIntent = PendingIntent.getActivity(
            this,
            1,
            Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )
        val notification = NotificationCompat.Builder(this, COMMAND_CHANNEL)
            .setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(title)
            .setContentText(text)
            .setStyle(NotificationCompat.BigTextStyle().bigText(text))
            .setContentIntent(pendingIntent)
            .setAutoCancel(true)
            .build()
        getSystemService(NotificationManager::class.java).notify(COMMAND_ID, notification)
    }

    companion object {
        private const val ONGOING_CHANNEL = "agent-connection"
        private const val COMMAND_CHANNEL = "teacher-commands"
        private const val ONGOING_ID = 1001
        private const val COMMAND_ID = 1002
        private const val ACTION_RECONNECT = "com.rdfonseca.iwebclassroom.agent.RECONNECT"

        fun start(context: Context) {
            launch(context, Intent(context, AgentService::class.java))
        }

        fun reconnect(context: Context) {
            launch(context, Intent(context, AgentService::class.java).setAction(ACTION_RECONNECT))
        }

        private fun launch(context: Context, intent: Intent) {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                context.startForegroundService(intent)
            } else {
                context.startService(intent)
            }
        }
    }
}
