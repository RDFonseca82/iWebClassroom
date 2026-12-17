package com.rdfonseca.iwebclassroom.agent.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import androidx.core.app.ServiceCompat
import com.rdfonseca.iwebclassroom.agent.MainActivity
import com.rdfonseca.iwebclassroom.agent.R
import com.rdfonseca.iwebclassroom.agent.network.AgentApi
import com.rdfonseca.iwebclassroom.agent.network.ClassroomHubConnection
import com.rdfonseca.iwebclassroom.agent.protocol.ClassroomCommand
import com.rdfonseca.iwebclassroom.agent.protocol.CommandKind
import com.rdfonseca.iwebclassroom.agent.runtime.AgentRuntime
import com.rdfonseca.iwebclassroom.agent.storage.AgentConfiguration
import com.rdfonseca.iwebclassroom.agent.storage.AgentPreferences
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

class AgentService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private lateinit var preferences: AgentPreferences
    private lateinit var overlay: ClassroomOverlayController
    private lateinit var screenCapture: ScreenCaptureController
    private var connection: ClassroomHubConnection? = null
    private var connectionJob: Job? = null
    @Volatile private var activeViewers: List<String> = emptyList()
    @Volatile private var publishesStudentScreen = true
    @Volatile private var overlayWarningShown = false

    override fun onCreate() {
        super.onCreate()
        preferences = AgentPreferences(this)
        overlay = ClassroomOverlayController(this)
        screenCapture = ScreenCaptureController(
            context = this,
            onFrame = { frame ->
                connection?.publishScreenFrame(frame, activeViewers, publishesStudentScreen)
            },
            onStopped = {
                activeViewers = emptyList()
                AgentRuntime.update { it.copy(captureAuthorized = false, captureRequested = false) }
                updateOngoingNotification("Partilha de ecrã desativada")
            }
        )
        createChannels()
        startConnectionForeground("A iniciar…")
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_AUTHORIZE_CAPTURE) {
            authorizeCapture(intent)
        } else if (intent?.action == ACTION_RECONNECT) {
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
        screenCapture.stop(notify = false)
        overlay.hide()
        AgentRuntime.update { it.copy(connected = false, status = "Serviço parado") }
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private suspend fun connectionLoop() {
        while (scope.isActive) {
            val baseConfiguration = preferences.load()
            if (baseConfiguration == null) {
                AgentRuntime.reset()
                stopSelf()
                return
            }

            try {
                val api = AgentApi()
                AgentRuntime.update { it.copy(configured = true, status = "A validar o dispositivo…") }
                var profile = api.profile(baseConfiguration)
                if (baseConfiguration.connectionMode.equals("cloud", ignoreCase = true) && !profile.isApproved) {
                    AgentRuntime.update {
                        it.copy(
                            configured = true,
                            connected = false,
                            status = "A aguardar aprovação do administrador da escola",
                            profile = profile,
                            activeLesson = null
                        )
                    }
                    updateOngoingNotification("A aguardar aprovação da escola")
                    delay(10_000)
                    continue
                }

                var roomSession = preferences.loadRoomSession()
                var activeConfiguration = roomSession?.configuration ?: baseConfiguration
                val initialLessonLookup = runCatching { api.activeLesson(activeConfiguration) }
                var lesson = initialLessonLookup.getOrNull() ?: roomSession?.lesson
                if (roomSession != null && initialLessonLookup.isSuccess && initialLessonLookup.getOrNull() == null) {
                    preferences.clearRoomSession()
                    roomSession = null
                    activeConfiguration = baseConfiguration
                    lesson = runCatching { api.activeLesson(activeConfiguration) }.getOrNull()
                }

                AgentRuntime.update {
                    it.copy(profile = profile, activeLesson = lesson, status = "A ligar ao servidor…")
                }
                connection = createConnection(activeConfiguration).also { it.start() }
                AgentRuntime.update {
                    it.copy(
                        configured = true,
                        connected = true,
                        status = lesson?.let { active -> "Em aula · ${active.roomName}" } ?: "Ligado",
                        profile = profile,
                        activeLesson = lesson,
                        captureAuthorized = screenCapture.isActive
                    )
                }
                updateOngoingNotification(lesson?.let { "Em aula · ${it.roomName}" } ?: "Ligado a ${profile.classroomId}")

                while (scope.isActive && connection?.isConnected == true) {
                    delay(10_000)
                    profile = runCatching { api.profile(baseConfiguration) }.getOrDefault(profile)
                    val lessonLookup = runCatching { api.activeLesson(activeConfiguration) }
                    val refreshedLesson = lessonLookup.getOrNull()
                    if (roomSession != null && lessonLookup.isSuccess && refreshedLesson == null) {
                        preferences.clearRoomSession()
                        AgentRuntime.update { it.copy(activeLesson = null) }
                        connection?.stop()
                        break
                    }
                    if (lessonLookup.isSuccess) lesson = refreshedLesson
                    AgentRuntime.update {
                        it.copy(
                            profile = profile,
                            activeLesson = lesson,
                            status = lesson?.let { active -> "Em aula · ${active.roomName}" } ?: "Ligado"
                        )
                    }
                }
                connection?.awaitClosed()?.let { throw it }
            } catch (exception: Exception) {
                AgentRuntime.update {
                    it.copy(connected = false, status = ConnectionDiagnostics.userMessage(exception))
                }
                updateOngoingNotification("A tentar restabelecer ligação")
            } finally {
                runCatching { connection?.stop() }
                connection = null
            }
            delay(3_000)
        }
    }

    private fun createConnection(configuration: AgentConfiguration) = ClassroomHubConnection(
        configuration = configuration,
        onCommand = ::handle,
        onScreenFrame = { frame ->
            AgentRuntime.update { it.copy(screenFrame = frame, blackout = false) }
            if (overlay.isAuthorized) {
                overlay.showFrame(frame)
            } else if (!overlayWarningShown) {
                overlayWarningShown = true
                notifyCommand(
                    "Espelhamento do professor",
                    "Autorize «Mostrar sobre outras aplicações» para ver o ecrã sem sair da aplicação atual."
                )
            }
        },
        onScreenStopped = {
            overlay.hide()
            AgentRuntime.update { it.copy(screenFrame = null) }
        },
        onLessonEnded = {
            preferences.clearRoomSession()
            activeViewers = emptyList()
            overlay.hide()
            AgentRuntime.update {
                it.copy(
                    activeLesson = null,
                    message = null,
                    blackout = false,
                    screenFrame = null,
                    captureRequested = false
                )
            }
            connection?.stop()
        }
    )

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
            CommandKind.START_BLACKOUT -> {
                AgentRuntime.update { it.copy(blackout = true, screenFrame = null) }
                if (overlay.isAuthorized) overlay.showBlackout()
                else notifyCommand(
                    "Atenção ao Professor",
                    "Abra o iWebClassroom e autorize a apresentação sobre outras aplicações."
                )
            }
            CommandKind.STOP_BLACKOUT -> {
                overlay.hide()
                AgentRuntime.update { it.copy(blackout = false) }
            }
            CommandKind.START_SCREEN_SHARE, CommandKind.START_STUDENT_VIEW -> {
                activeViewers = command.payload.asJsonObject.getAsJsonArray("viewerAgentIds")
                    ?.mapNotNull { runCatching { it.asString }.getOrNull() }
                    ?: emptyList()
                publishesStudentScreen = command.kind == CommandKind.START_STUDENT_VIEW
                AgentRuntime.update {
                    it.copy(
                        captureRequested = true,
                        message = if (screenCapture.isActive) null else
                            "O professor pediu a partilha do ecrã. Autorize-a no iWebClassroom."
                    )
                }
                if (!screenCapture.isActive) {
                    notifyCommand("Autorização necessária", "Abra o iWebClassroom para autorizar a partilha do ecrã.")
                }
            }
            CommandKind.STOP_SCREEN_SHARE, CommandKind.STOP_STUDENT_VIEW -> {
                connection?.publishScreenStopped(activeViewers)
                activeViewers = emptyList()
                AgentRuntime.update { it.copy(captureRequested = false) }
            }
            CommandKind.STOP_MEDIA -> {
                overlay.hide()
                AgentRuntime.update { it.copy(screenFrame = null) }
            }
        }
    }

    private fun authorizeCapture(intent: Intent) {
        val resultCode = intent.getIntExtra(EXTRA_CAPTURE_RESULT_CODE, 0)
        val resultData = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            intent.getParcelableExtra(EXTRA_CAPTURE_DATA, Intent::class.java)
        } else {
            @Suppress("DEPRECATION")
            intent.getParcelableExtra(EXTRA_CAPTURE_DATA)
        } ?: return
        runCatching {
            val types = ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION or
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
                    ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
                } else 0
            ServiceCompat.startForeground(
                this,
                ONGOING_ID,
                ongoingNotification("Partilha de ecrã autorizada"),
                types
            )
            screenCapture.start(resultCode, resultData)
            AgentRuntime.update { it.copy(captureAuthorized = true, message = null) }
        }.onFailure { error ->
            AgentRuntime.update {
                it.copy(
                    captureAuthorized = false,
                    message = "Não foi possível iniciar a partilha: ${error.message}"
                )
            }
            startConnectionForeground("Ligado à sala")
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

    private fun startConnectionForeground(text: String) {
        val type = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
        } else 0
        ServiceCompat.startForeground(this, ONGOING_ID, ongoingNotification(text), type)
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
        private const val ACTION_AUTHORIZE_CAPTURE = "com.rdfonseca.iwebclassroom.agent.AUTHORIZE_CAPTURE"
        private const val EXTRA_CAPTURE_RESULT_CODE = "capture-result-code"
        private const val EXTRA_CAPTURE_DATA = "capture-result-data"

        fun start(context: Context) {
            launch(context, Intent(context, AgentService::class.java))
        }

        fun reconnect(context: Context) {
            launch(context, Intent(context, AgentService::class.java).setAction(ACTION_RECONNECT))
        }

        fun authorizeScreenCapture(context: Context, resultCode: Int, data: Intent) {
            launch(
                context,
                Intent(context, AgentService::class.java)
                    .setAction(ACTION_AUTHORIZE_CAPTURE)
                    .putExtra(EXTRA_CAPTURE_RESULT_CODE, resultCode)
                    .putExtra(EXTRA_CAPTURE_DATA, data)
            )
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
