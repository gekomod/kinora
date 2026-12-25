package pl.kinora.data

/**
 * Liczy bezczynność dla wygaszacza. Dopóki coś „trzyma” zegar (odtwarzanie, zwiastun),
 * bezczynności nie ma; po puszczeniu liczymy od zera.
 */
class IdleClock(private val now: () -> Long) {
    private var last = now()
    private var holds = 0

    fun touch() {
        last = now()
    }

    fun hold() {
        holds++
    }

    fun release() {
        if (holds > 0) holds--
        touch()
    }

    val idleFor: Long get() = now() - last

    /** Ile jeszcze do upływu [delay]; null, gdy coś się odtwarza. */
    fun remaining(delay: Long): Long? = if (holds > 0) null else (delay - idleFor).coerceAtLeast(0)
}
