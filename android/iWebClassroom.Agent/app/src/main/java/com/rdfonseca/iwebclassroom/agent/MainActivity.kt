package com.rdfonseca.iwebclassroom.agent

import android.Manifest
import android.content.Intent
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.rdfonseca.iwebclassroom.agent.storage.AgentConfiguration
import com.rdfonseca.iwebclassroom.agent.storage.AgentPreferences
import com.rdfonseca.iwebclassroom.agent.network.AgentApi
import com.rdfonseca.iwebclassroom.agent.network.CertificateTrust
import com.rdfonseca.iwebclassroom.agent.protocol.EnrollmentRequest
import com.rdfonseca.iwebclassroom.agent.runtime.AgentRuntime
import com.rdfonseca.iwebclassroom.agent.runtime.AgentUiState
import com.rdfonseca.iwebclassroom.agent.service.AgentService
import kotlinx.coroutines.launch
import java.net.URI

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val preferences = AgentPreferences(this)
        if (preferences.load() != null) {
            AgentRuntime.update { it.copy(configured = true) }
            AgentService.start(this)
        }
        setContent {
            IWebClassroomTheme {
                AgentApp(preferences)
            }
        }
    }
}

@Composable
private fun AgentApp(preferences: AgentPreferences) {
    val context = LocalContext.current
    val state by AgentRuntime.state.collectAsState()
    val permissionLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { }
    LaunchedEffect(Unit) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            permissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
        }
    }

    when {
        state.blackout -> BlackoutView()
        state.screenFrame != null -> ScreenFrameView(state.screenFrame!!)
        preferences.load() == null -> EnrollmentView(preferences)
        else -> StatusView(state, preferences)
    }
}

@Composable
private fun EnrollmentView(preferences: AgentPreferences) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var cloudMode by remember { mutableStateOf(false) }
    var server by remember { mutableStateOf("") }
    var schoolIdentifier by remember { mutableStateOf("") }
    var displayName by remember { mutableStateOf(Build.MODEL ?: "Tablet Android") }
    var certificateReady by remember { mutableStateOf(preferences.importedCertificate() != null) }
    var working by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<String?>(null) }

    val importCertificate = rememberLauncherForActivityResult(
        ActivityResultContracts.OpenDocument()
    ) { uri ->
        if (uri != null) {
            runCatching {
                val bytes = context.contentResolver.openInputStream(uri)?.use { it.readBytes() }
                    ?: error("Não foi possível ler o certificado.")
                CertificateTrust.validate(bytes)
                preferences.saveImportedCertificate(bytes)
                certificateReady = true
                error = null
            }.onFailure { error = it.message }
        }
    }

    Surface(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(24.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Column(
                modifier = Modifier.widthIn(max = 620.dp),
                verticalArrangement = Arrangement.spacedBy(16.dp)
            ) {
                Text("iWebClassroom", style = MaterialTheme.typography.headlineLarge, fontWeight = FontWeight.Bold)
                Text(
                    "Agente Android para tablets e Chromebooks",
                    style = MaterialTheme.typography.titleMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                Text("Tipo de servidor", fontWeight = FontWeight.SemiBold)
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    Button(
                        onClick = { cloudMode = false },
                        colors = if (!cloudMode) ButtonDefaults.buttonColors()
                        else ButtonDefaults.outlinedButtonColors()
                    ) { Text("Servidor local") }
                    Button(
                        onClick = { cloudMode = true },
                        colors = if (cloudMode) ButtonDefaults.buttonColors()
                        else ButtonDefaults.outlinedButtonColors()
                    ) { Text("iWebIT Cloud") }
                }
                OutlinedTextField(
                    value = server,
                    onValueChange = { server = it },
                    label = { Text(if (cloudMode) "Endereço do servidor Cloud" else "Servidor local da escola") },
                    placeholder = { Text(if (cloudMode) "classroom-srv01.iwebclassroom.app" else "servidor-escola.local") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                if (cloudMode) {
                    OutlinedTextField(
                        value = schoolIdentifier,
                        onValueChange = { schoolIdentifier = it },
                        label = { Text("NIF da escola") },
                        placeholder = { Text("500000000") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                }
                OutlinedTextField(
                    value = displayName,
                    onValueChange = { displayName = it },
                    label = { Text("Nome deste dispositivo") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                if (!cloudMode) Card(colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceVariant)) {
                    Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        Text("1. Certificado da escola", fontWeight = FontWeight.SemiBold)
                        Text("Descarregue o certificado pelo navegador e importe-o aqui. O agente nunca aceita ligações sem TLS.")
                        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            OutlinedButton(onClick = {
                                runCatching {
                                    val normalized = AgentApi.normalizeServerUrl(server, false)
                                    val host = URI(normalized).host
                                    val url = Uri.parse("http://$host:7080/api/v1/certificate/root")
                                    context.startActivity(Intent(Intent.ACTION_VIEW, url))
                                }.onFailure { error = it.message }
                            }) { Text("Descarregar") }
                            OutlinedButton(onClick = {
                                importCertificate.launch(arrayOf(
                                    "application/x-x509-ca-cert",
                                    "application/pkix-cert",
                                    "application/octet-stream"
                                ))
                            }) { Text(if (certificateReady) "Certificado importado" else "Importar") }
                        }
                    }
                }
                if (cloudMode) {
                    Card(colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceVariant)) {
                        Text(
                            "A ligação Cloud usa um certificado público HTTPS. O NIF associa este dispositivo à escola na consola iWebIT.",
                            Modifier.padding(16.dp)
                        )
                    }
                }
                Button(
                    enabled = !working && server.isNotBlank() && displayName.isNotBlank() &&
                        (if (cloudMode) schoolIdentifier.isNotBlank() else certificateReady),
                    onClick = {
                        working = true
                        error = null
                        scope.launch {
                            runCatching {
                                val certificate = if (cloudMode) null else requireNotNull(preferences.importedCertificate())
                                val normalizedIdentifier = if (cloudMode) {
                                    AgentApi.normalizeSchoolIdentifier(schoolIdentifier)
                                } else null
                                val (serverUrl, response) = AgentApi().enroll(
                                    server,
                                    certificate,
                                    EnrollmentRequest(
                                        machineId = preferences.machineId(),
                                        displayName = displayName.trim(),
                                        schoolIdentifier = normalizedIdentifier
                                    ),
                                    cloudMode
                                )
                                preferences.save(
                                    AgentConfiguration(
                                        serverUrl,
                                        displayName.trim(),
                                        response.agentId,
                                        response.agentToken,
                                        certificate,
                                        if (cloudMode) "cloud" else "local",
                                        normalizedIdentifier
                                    )
                                )
                                AgentRuntime.update { it.copy(configured = true, status = "A ligar…") }
                                AgentService.start(context)
                            }.onFailure { error = it.message }
                            working = false
                        }
                    },
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text(if (working) "A ativar…" else "Ativar agente")
                }
                error?.let {
                    Text(it, color = MaterialTheme.colorScheme.error)
                }
            }
        }
    }
}

@Composable
private fun StatusView(state: AgentUiState, preferences: AgentPreferences) {
    val context = LocalContext.current
    val configuration = preferences.load()
    Surface(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier.fillMaxSize().padding(24.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Column(
                modifier = Modifier.widthIn(max = 720.dp),
                verticalArrangement = Arrangement.spacedBy(16.dp)
            ) {
                Text("iWebClassroom", style = MaterialTheme.typography.headlineLarge, fontWeight = FontWeight.Bold)
                Card(
                    colors = CardDefaults.cardColors(
                        containerColor = if (state.connected) Color(0xFFDCFCE7) else Color(0xFFFFF7ED)
                    )
                ) {
                    Column(Modifier.fillMaxWidth().padding(20.dp)) {
                        Text(if (state.connected) "Ligado" else "A ligar", fontWeight = FontWeight.Bold)
                        Text(state.status)
                        configuration?.let {
                            Text("Servidor: " + if (it.connectionMode == "cloud") "iWebIT Cloud" else "Local")
                            it.schoolIdentifier?.let { nif -> Text("NIF: $nif") }
                        }
                        state.profile?.let {
                            Spacer(Modifier.height(8.dp))
                            Text("Dispositivo: " + it.displayName)
                            Text("Sala: " + it.classroomId)
                            Text("Perfil: " + if (it.role == 1) "Professor" else "Aluno")
                        }
                    }
                }
                state.message?.let {
                    Card {
                        Text(it, Modifier.padding(20.dp), style = MaterialTheme.typography.titleMedium)
                    }
                }
                if (state.captureRequested) {
                    Text(
                        "A partilha de ecrã requer autorização visível do utilizador no Android.",
                        color = MaterialTheme.colorScheme.primary
                    )
                }
                if (state.profile?.role == 1 && configuration != null) {
                    Button(
                        onClick = {
                            context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(configuration.serverUrl)))
                        },
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Abrir painel do professor") }
                }
                OutlinedButton(
                    onClick = {
                        context.stopService(Intent(context, AgentService::class.java))
                        preferences.clear()
                        AgentRuntime.reset()
                    },
                    modifier = Modifier.fillMaxWidth(),
                    colors = ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.error)
                ) { Text("Remover configuração") }
            }
        }
    }
}

@Composable
private fun BlackoutView() {
    Box(
        Modifier.fillMaxSize().background(Color.Black),
        contentAlignment = Alignment.Center
    ) {
        Text(
            "Atenção ao professor",
            color = Color.White,
            style = MaterialTheme.typography.headlineLarge,
            textAlign = TextAlign.Center
        )
    }
}

@Composable
private fun ScreenFrameView(frame: ByteArray) {
    val bitmap = remember(frame) { BitmapFactory.decodeByteArray(frame, 0, frame.size)?.asImageBitmap() }
    Box(Modifier.fillMaxSize().background(Color.Black), contentAlignment = Alignment.Center) {
        bitmap?.let {
            Image(it, "Ecrã partilhado pelo professor", Modifier.fillMaxSize(), contentScale = ContentScale.Fit)
        }
    }
}

@Composable
private fun IWebClassroomTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = lightColorScheme(
            primary = Color(0xFF4F46E5),
            secondary = Color(0xFF0891B2),
            background = Color(0xFFF8FAFC),
            surface = Color.White
        ),
        content = content
    )
}
