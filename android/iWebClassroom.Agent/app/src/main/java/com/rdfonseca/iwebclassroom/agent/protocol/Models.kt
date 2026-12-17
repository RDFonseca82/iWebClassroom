package com.rdfonseca.iwebclassroom.agent.protocol

import com.google.gson.JsonElement

data class EnrollmentRequest(
    val machineId: String,
    val displayName: String,
    val role: Int = 0,
    val classroomId: String = "PENDENTE",
    val enrollmentCode: String = "",
    val isShared: Boolean = false,
    val clientPlatform: String = "android",
    val schoolIdentifier: String? = null,
    val schoolId: String? = null
)

data class EnrollmentResponse(
    val agentId: String,
    val agentToken: String,
    val serverVersion: String
)

data class AgentProfile(
    val agentId: String,
    val displayName: String,
    val role: Int,
    val classroomId: String,
    val isShared: Boolean,
    val isOnline: Boolean,
    val isAssigned: Boolean,
    val clientPlatform: String,
    val schoolIdentifier: String? = null,
    val isApproved: Boolean = true
)

data class ResolveRoomRequest(
    val code: String,
    val studentName: String
)

data class RoamingJoinRequest(
    val handoffToken: String,
    val clientPlatform: String = "android"
)

data class LessonParticipantSummary(
    val agentId: String,
    val studentName: String
)

data class LessonSessionSummary(
    val lessonId: String,
    val roomId: String,
    val teacherAgentId: String,
    val teacherId: String,
    val teacherDisplayName: String,
    val roomName: String,
    val startedAtUtc: String,
    val expiresAtUtc: String,
    val participants: List<LessonParticipantSummary> = emptyList(),
    val joinCode: String? = null,
    val isTemporary: Boolean = false,
    val activePresentation: String? = null
)

data class ResolveRoomResponse(
    val isLocal: Boolean,
    val roomName: String,
    val serverUrls: List<String> = emptyList(),
    val handoffToken: String? = null,
    val lesson: LessonSessionSummary? = null
)

data class RoamingJoinResponse(
    val serverUrl: String,
    val enrollment: EnrollmentResponse,
    val lesson: LessonSessionSummary
)

data class ClassroomCommand(
    val commandId: String,
    val kind: Int,
    val payload: JsonElement,
    val issuedAtUtc: String
)

object CommandKind {
    const val SHOW_MESSAGE = 0
    const val LAUNCH_APPLICATION = 1
    const val START_SCREEN_SHARE = 2
    const val STOP_SCREEN_SHARE = 3
    const val CHECK_FOR_UPDATE = 4
    const val START_BLACKOUT = 5
    const val STOP_BLACKOUT = 6
    const val START_STUDENT_VIEW = 7
    const val STOP_STUDENT_VIEW = 8
    const val SHOW_MEDIA = 9
    const val STOP_MEDIA = 10
}
