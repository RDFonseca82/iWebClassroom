package com.rdfonseca.iwebclassroom.agent.service

import android.app.Activity
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.PixelFormat
import android.hardware.display.DisplayManager
import android.hardware.display.VirtualDisplay
import android.media.ImageReader
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.Handler
import android.os.HandlerThread
import android.os.Looper
import java.io.ByteArrayOutputStream
import kotlin.math.max
import kotlin.math.roundToInt

internal class ScreenCaptureController(
    private val context: Context,
    private val onFrame: (ByteArray) -> Unit,
    private val onStopped: () -> Unit
) {
    private var projection: MediaProjection? = null
    private var virtualDisplay: VirtualDisplay? = null
    private var reader: ImageReader? = null
    private var thread: HandlerThread? = null
    private var lastFrameAt = 0L
    private var stopping = false

    val isActive: Boolean get() = projection != null

    fun start(resultCode: Int, resultData: Intent) {
        require(resultCode == Activity.RESULT_OK)
        stop(notify = false)
        val manager = context.getSystemService(MediaProjectionManager::class.java)
        val activeProjection = requireNotNull(manager.getMediaProjection(resultCode, resultData))
        projection = activeProjection
        activeProjection.registerCallback(object : MediaProjection.Callback() {
            override fun onStop() {
                if (!stopping) stop(notify = true)
            }
        }, Handler(Looper.getMainLooper()))

        val metrics = context.resources.displayMetrics
        val scale = minOf(1f, 1024f / max(metrics.widthPixels, metrics.heightPixels).toFloat())
        val width = max(2, (metrics.widthPixels * scale).roundToInt())
        val height = max(2, (metrics.heightPixels * scale).roundToInt())
        val captureThread = HandlerThread("iWebClassroom-ScreenCapture").also { it.start() }
        thread = captureThread
        val imageReader = ImageReader.newInstance(width, height, PixelFormat.RGBA_8888, 2)
        reader = imageReader
        imageReader.setOnImageAvailableListener({ source ->
            val now = System.currentTimeMillis()
            val image = source.acquireLatestImage() ?: return@setOnImageAvailableListener
            try {
                if (now - lastFrameAt < 220) return@setOnImageAvailableListener
                lastFrameAt = now
                val plane = image.planes.first()
                val rowPadding = plane.rowStride - plane.pixelStride * width
                val paddedWidth = width + rowPadding / plane.pixelStride
                val padded = Bitmap.createBitmap(paddedWidth, height, Bitmap.Config.ARGB_8888)
                padded.copyPixelsFromBuffer(plane.buffer)
                val cropped = Bitmap.createBitmap(padded, 0, 0, width, height)
                val output = ByteArrayOutputStream()
                cropped.compress(Bitmap.CompressFormat.JPEG, 48, output)
                padded.recycle()
                cropped.recycle()
                output.toByteArray().takeIf { it.size <= 1_500_000 }?.let(onFrame)
            } finally {
                image.close()
            }
        }, Handler(captureThread.looper))
        virtualDisplay = activeProjection.createVirtualDisplay(
            "iWebClassroom classroom screen",
            width,
            height,
            metrics.densityDpi,
            DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR,
            imageReader.surface,
            null,
            Handler(captureThread.looper)
        )
    }

    fun stop(notify: Boolean = true) {
        stopping = true
        virtualDisplay?.release()
        virtualDisplay = null
        reader?.close()
        reader = null
        projection?.stop()
        projection = null
        thread?.quitSafely()
        thread = null
        stopping = false
        if (notify) onStopped()
    }
}
