import { useEffect, useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'

import CommentEditor from './CommentEditor'
import CaptchaField from './CaptchaField'
import AttachmentField from '../attachments/AttachmentField'
import { validateAttachment } from '../../utils/attachmentValidation'

import { createComment } from '../../api/commentsApi'
import { ApiError, getErrorMessage } from '../../api/httpClient'

import { useCaptcha } from '../../hooks/useCaptcha'

import type {
  CommentDto,
  CreateCommentRequest,
} from '../../models/comment'

import { validateComment } from '../../utils/validation'

import type {
  CommentFormErrors,
} from '../../utils/validation'

interface CommentFormProps {
  parentCommentId: number | null
  onCreated: (comment: CommentDto) => void
  onCancel: () => void
}

interface FormValues {
  userName: string
  email: string
  homePage: string
  text: string
}

const INITIAL_VALUES: FormValues = {
  userName: '',
  email: '',
  homePage: '',
  text: '',
}

const FORM_FIELDS = [
  {
    name: 'userName',
    label: 'User name',
    type: 'text',
    maxLength: 100,
    required: true,
    autoComplete: 'username',
  },
  {
    name: 'email',
    label: 'Email',
    type: 'email',
    maxLength: 255,
    required: true,
    autoComplete: 'email',
  },
  {
    name: 'homePage',
    label: 'Home page',
    type: 'url',
    maxLength: 2048,
    required: false,
    autoComplete: 'url',
  },
] as const

export default function CommentForm({
  parentCommentId,
  onCreated,
  onCancel,
}: CommentFormProps) {
  const formId = useId()

  const captcha = useCaptcha()

  const [values, setValues] =
    useState<FormValues>(INITIAL_VALUES)

  const [attachment, setAttachment] =
    useState<File | null>(null)

  const [errors, setErrors] =
    useState<CommentFormErrors>({})

  const [serverError, setServerError] =
    useState<string | null>(null)

  const [isSubmitting, setIsSubmitting] =
    useState(false)

  const activeRequest =
    useRef<AbortController | null>(null)

  useEffect(() => {
    return () => {
      activeRequest.current?.abort()
    }
  }, [])

  function clearFieldErrors(...fields: string[]) {
    setErrors(previous => {
      const next = { ...previous }

      for (const field of fields) {
        delete next[field]
      }

      return next
    })
  }

  function updateField(
    field: keyof FormValues,
    value: string,
  ) {
    setValues(previous => ({
      ...previous,
      [field]: value,
    }))

    clearFieldErrors(field)
    setServerError(null)
  }

  function updateAttachment(file: File | null) {
    setAttachment(file)
    setServerError(null)

    const error = file
      ? validateAttachment(file)
      : null

    setErrors(previous => {
      const next = { ...previous }

      delete next.attachment

      if (error) {
        next.attachment = [error]
      }

      return next
    })
  }

  function updateCaptchaAnswer(value: string) {
    captcha.updateAnswer(value)

    clearFieldErrors(
      'captchaId',
      'captchaAnswer',
    )

    setServerError(null)
  }

  function refreshCaptcha() {
    if (activeRequest.current !== null) {
      return
    }

    clearFieldErrors(
      'captchaId',
      'captchaAnswer',
    )

    setServerError(null)

    void captcha.refresh()
  }

  async function handleSubmit(
    event: FormEvent<HTMLFormElement>,
  ): Promise<void> {
    event.preventDefault()

    if (activeRequest.current !== null) {
      return
    }

    setServerError(null)

    const request: CreateCommentRequest = {
      userName: values.userName.trim(),
      email: values.email.trim(),
      homePage: values.homePage.trim() || null,
      text: values.text,
      parentCommentId,
      captchaId: captcha.challenge?.id ?? '',
      captchaAnswer: captcha.answer.trim(),
    }

    const validationErrors = validateComment(request)

    if (attachment) {
      const attachmentError = validateAttachment(attachment)

      if (attachmentError) {
        validationErrors.attachment = [attachmentError]
      }
    }

    const captchaValidationError =
      captcha.getValidationError()

    if (captchaValidationError) {
      delete validationErrors.captchaId

      validationErrors.captchaAnswer = [
        captchaValidationError,
      ]
    }

    setErrors(validationErrors)

    if (Object.keys(validationErrors).length > 0) {
      return
    }

    const controller = new AbortController()

    activeRequest.current = controller
    setIsSubmitting(true)

    let createdComment: CommentDto | null = null

    try {
      createdComment = await createComment(
        request,
        controller.signal,
        attachment,
      )
    } catch (error: unknown) {
      if (!controller.signal.aborted) {
        if (error instanceof ApiError) {
          const fieldErrors = Object.fromEntries(
            Object.entries(error.validationErrors).map(
              ([key, messages]) => [
                key.charAt(0).toLowerCase() + key.slice(1),
                messages,
              ],
            ),
          )

          setErrors(fieldErrors)

          if (error.status === 429) {
            setServerError(
              'Too many requests. Please wait before trying again.',
            )
          } else if (error.status === 503) {
            setServerError(
              'The service is temporarily unavailable. Please try again later.',
            )
          } else {
            setServerError(getErrorMessage(error))
          }
        } else {
          setServerError(getErrorMessage(error))
        }

        void captcha.refresh()
      }
    } finally {
      activeRequest.current = null

      if (!controller.signal.aborted) {
        setIsSubmitting(false)
      }
    }

    if (
      createdComment !== null &&
      !controller.signal.aborted
    ) {
      onCreated(createdComment)
    }
  }

  function renderErrors(field: string) {
    const messages = errors[field]

    if (!messages?.length) {
      return null
    }

    return (
      <div
        id={`${formId}-${field}-errors`}
        className="field-error"
        role="alert"
      >
        {messages.map((message, index) => (
          <div key={index}>{message}</div>
        ))}
      </div>
    )
  }

  const captchaError = [
    ...(errors.captchaId ?? []),
    ...(errors.captchaAnswer ?? []),
  ].join(' ')

  const canSubmit =
    !isSubmitting &&
    !captcha.isLoading &&
    !captcha.isExpired &&
    captcha.challenge !== null

  return (
    <form
      className="comment-form"
      onSubmit={handleSubmit}
      noValidate
      aria-busy={isSubmitting}
    >
      <h3>
        {parentCommentId === null
          ? 'Add comment'
          : 'Write a reply'}
      </h3>

      <fieldset disabled={isSubmitting}>
        <div className="form-grid">
          {FORM_FIELDS.map(field => (
            <div
              className="form-field"
              key={field.name}
            >
              <label htmlFor={`${formId}-${field.name}`}>
                {field.label}
                {field.required && ' *'}
              </label>

              <input
                id={`${formId}-${field.name}`}
                name={field.name}
                type={field.type}
                value={values[field.name]}
                maxLength={field.maxLength}
                required={field.required}
                autoComplete={field.autoComplete}
                aria-invalid={Boolean(errors[field.name])}
                aria-describedby={
                  errors[field.name]
                    ? `${formId}-${field.name}-errors`
                    : undefined
                }
                onChange={event =>
                  updateField(
                    field.name,
                    event.target.value,
                  )
                }
              />

              {renderErrors(field.name)}
            </div>
          ))}
        </div>

        <div className="form-field">
          <label htmlFor={`${formId}-text`}>
            Comment *
          </label>

          <CommentEditor
            id={`${formId}-text`}
            value={values.text}
            disabled={isSubmitting}
            invalid={Boolean(errors.text)}
            describedBy={
              errors.text
                ? `${formId}-text-errors`
                : undefined
            }
            onChange={value =>
              updateField('text', value)
            }
          />

          {renderErrors('text')}
        </div>

        <AttachmentField
          file={attachment}
          disabled={isSubmitting}
          error={errors.attachment?.join(' ')}
          onChange={updateAttachment}
        />

        <CaptchaField
          challenge={captcha.challenge}
          answer={captcha.answer}
          remainingSeconds={captcha.remainingSeconds}
          isLoading={captcha.isLoading}
          isExpired={captcha.isExpired}
          disabled={isSubmitting}
          error={captcha.error}
          validationError={captchaError || undefined}
          onAnswerChange={updateCaptchaAnswer}
          onRefresh={refreshCaptcha}
        />

        {serverError && (
          <div className="form-server-error" role="alert">
            {serverError}
          </div>
        )}

        <div className="form-actions">
          <button
            type="submit"
            className="primary-button"
            disabled={!canSubmit}
          >
            {isSubmitting ? 'Submitting...' : 'Submit'}
          </button>

          <button
            type="button"
            className="secondary-button"
            onClick={onCancel}
          >
            Cancel
          </button>
        </div>
      </fieldset>
    </form>
  )
}
