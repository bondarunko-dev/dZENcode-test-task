import { useId } from 'react'

import { CAPTCHA_LENGTH } from '../../models/captcha'

import type { CaptchaChallenge } from '../../models/captcha'

interface CaptchaFieldProps {
  challenge: CaptchaChallenge | null
  answer: string
  remainingSeconds: number
  isLoading: boolean
  isExpired: boolean
  disabled: boolean
  error: string | null
  validationError?: string
  onAnswerChange: (value: string) => void
  onRefresh: () => void
}

function formatRemainingTime(seconds: number): string {
  const minutes = Math.floor(seconds / 60)
  const remainder = seconds % 60

  return (
    String(minutes).padStart(2, '0') +
    ':' +
    String(remainder).padStart(2, '0')
  )
}

export default function CaptchaField({
  challenge,
  answer,
  remainingSeconds,
  isLoading,
  isExpired,
  disabled,
  error,
  validationError,
  onAnswerChange,
  onRefresh,
}: CaptchaFieldProps) {
  const id = useId()

  const inputDisabled =
    disabled ||
    isLoading ||
    isExpired ||
    !challenge

  return (
    <section
      className="captcha-field"
      aria-label="CAPTCHA verification"
      aria-busy={isLoading}
    >
      <h4>CAPTCHA verification *</h4>

      <div className="captcha-image-row">
        <div className="captcha-image-container">
          {isLoading ? (
            <span role="status">
              Loading CAPTCHA...
            </span>
          ) : challenge ? (
            <img
              className={
                isExpired
                  ? 'captcha-image captcha-image--expired'
                  : 'captcha-image'
              }
              src={`data:image/png;base64,${challenge.imageBase64}`}
              alt="CAPTCHA verification challenge"
              width={240}
              height={80}
            />
          ) : (
            <span>CAPTCHA unavailable</span>
          )}
        </div>

        <button
          type="button"
          className="secondary-button"
          disabled={disabled || isLoading}
          onClick={onRefresh}
        >
          Refresh
        </button>
      </div>

      {challenge && (
        <div
          className={
            isExpired
              ? 'captcha-timer captcha-timer--expired'
              : 'captcha-timer'
          }
        >
          {isExpired
            ? 'CAPTCHA expired. Please refresh.'
            : `Expires in: ${formatRemainingTime(remainingSeconds)}`}
        </div>
      )}

      {error && (
        <div className="field-error" role="alert">
          {error}
        </div>
      )}

      <div className="form-field">
        <label htmlFor={`${id}-answer`}>
          Enter the characters from the image *
        </label>

        <input
          id={`${id}-answer`}
          name="captchaAnswer"
          className="captcha-answer"
          type="text"
          value={answer}
          maxLength={CAPTCHA_LENGTH}
          autoComplete="off"
          autoCapitalize="characters"
          spellCheck={false}
          required
          disabled={inputDisabled}
          aria-invalid={Boolean(validationError)}
          aria-describedby={
            validationError
              ? `${id}-error`
              : undefined
          }
          onChange={event =>
            onAnswerChange(event.target.value)
          }
        />

        {validationError && (
          <div
            id={`${id}-error`}
            className="field-error"
            role="alert"
          >
            {validationError}
          </div>
        )}
      </div>
    </section>
  )
}
