import {
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react'

import { getCaptcha } from '../api/captchaApi'
import { ApiError, getErrorMessage } from '../api/httpClient'
import { CAPTCHA_PATTERN } from '../models/captcha'

import type { CaptchaChallenge } from '../models/captcha'

interface ActiveCaptcha {
  challenge: CaptchaChallenge
  expiresAt: number
}

export function useCaptcha() {
  const [active, setActive] =
    useState<ActiveCaptcha | null>(null)

  const [answer, setAnswer] = useState('')
  const [remainingSeconds, setRemainingSeconds] =
    useState(0)

  const [isLoading, setIsLoading] = useState(true)

  const [error, setError] =
    useState<string | null>(null)

  const activeRequest =
    useRef<AbortController | null>(null)

  const refresh = useCallback(async () => {
    activeRequest.current?.abort()

    const controller = new AbortController()

    activeRequest.current = controller

    setActive(null)
    setAnswer('')
    setRemainingSeconds(0)
    setError(null)
    setIsLoading(true)

    const requestedAt = Date.now()

    try {
      const challenge = await getCaptcha(
        controller.signal,
      )

      if (controller.signal.aborted) {
        return
      }

      const expiresAt =
        requestedAt +
        challenge.expiresInSeconds * 1000

      setActive({
        challenge,
        expiresAt,
      })

      setRemainingSeconds(
        Math.max(
          0,
          Math.ceil(
            (expiresAt - Date.now()) / 1000,
          ),
        ),
      )
    } catch (requestError: unknown) {
      if (controller.signal.aborted) {
        return
      }

      if (
        requestError instanceof ApiError &&
        requestError.status === 429
      ) {
        setError(
          'Too many CAPTCHA requests. Please wait before retrying.',
        )
      } else if (
        requestError instanceof ApiError &&
        requestError.status === 503
      ) {
        setError(
          'CAPTCHA service is temporarily unavailable.',
        )
      } else {
        setError(getErrorMessage(requestError))
      }
    } finally {
      if (activeRequest.current === controller) {
        activeRequest.current = null

        if (!controller.signal.aborted) {
          setIsLoading(false)
        }
      }
    }
  }, [])

  useEffect(() => {
    const timeout = window.setTimeout(() => {
      void refresh()
    }, 0)

    return () => {
      window.clearTimeout(timeout)
      activeRequest.current?.abort()
      activeRequest.current = null
    }
  }, [refresh])

  useEffect(() => {
    if (!active) {
      return
    }

    const interval = window.setInterval(() => {
      const remaining = Math.max(
        0,
        Math.ceil(
          (active.expiresAt - Date.now()) / 1000,
        ),
      )

      setRemainingSeconds(remaining)

      if (remaining === 0) {
        window.clearInterval(interval)
      }
    }, 1000)

    return () => {
      window.clearInterval(interval)
    }
  }, [active])

  function updateAnswer(value: string) {
    setAnswer(value.toUpperCase())
  }

  function getValidationError(): string | null {
    if (isLoading) {
      return 'Please wait for CAPTCHA to load.'
    }

    if (!active) {
      return 'Please load a CAPTCHA challenge.'
    }

    if (Date.now() >= active.expiresAt) {
      return 'CAPTCHA has expired. Please refresh it.'
    }

    if (!CAPTCHA_PATTERN.test(answer.trim())) {
      return 'Enter the six characters from the image.'
    }

    return null
  }

  return {
    challenge: active?.challenge ?? null,
    answer,
    remainingSeconds,
    isLoading,
    isExpired:
      active !== null && remainingSeconds === 0,
    error,
    refresh,
    updateAnswer,
    getValidationError,
  }
}
