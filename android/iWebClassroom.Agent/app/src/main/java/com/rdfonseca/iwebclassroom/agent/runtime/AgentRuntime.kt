package com.rdfonseca.iwebclassroom.agent.runtime

import com.rdfonseca.iwebclassroom.agent.protocol.AgentProfile
import com.rdfonseca.iwebclassroom.agent.protocol.LessonSessionSummary
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow

data class AgentUiState(
    val configured: Boolean = false,
    val connected: Boolean = false,
    val status: String = "Por configurar",
    val profile: AgentProfile? = null,
    val activeLesson: LessonSessionSummary? = null,
    val message: String? = null,
    val blackout: Boolean = false,
    val screenFrame: ByteArray? = null,
    val captureRequested: Boolean = false,
    val captureAuthorized: Boolean = false
)

object AgentRuntime {
    private val mutableState = MutableStateFlow(AgentUiState())
    val state = mutableState.asStateFlow()

    fun update(block: (AgentUiState) -> AgentUiState) {
        mutableState.value = block(mutableState.value)
    }

    fun reset(configured: Boolean = false) {
        mutableState.value = AgentUiState(configured = configured)
    }
}
