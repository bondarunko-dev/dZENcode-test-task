import { useEffect, useId, useRef, useState } from 'react'
import type { FormEvent } from 'react'

import { createComment } from '../../api/commentsApi'
import { ApiError, getErrorMessage } from '../../api/httpClient'

import type {
  CommentDto,
  CreateCommentRequest,
} from '../../models/comment'

import {
  validateComment,
} from '../../utils/validation'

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

  const [values, setValues] =
    useState<FormValues>(INITIAL_VALUES)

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

  function updateField(
    field: keyof FormValues,
    value: string,
  ) {
    setValues(previous => ({
      ...previous,
      [field]: value,
    }))

    setErrors(previous => {
      const next = { ...previous }
      delete next[field]
      return next
    })

    setServerError(null)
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
    }

    const validationErrors = validateComment(request)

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
        }

        setServerError(getErrorMessage(error))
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

          <textarea
            id={`${formId}-text`}
            name="text"
            rows={5}
            required
            maxLength={10000}
            value={values.text}
            aria-invalid={Boolean(errors.text)}
            aria-describedby={
              errors.text
                ? `${formId}-text-errors`
                : undefined
            }
            onChange={event =>
              updateField('text', event.target.value)
            }
          />

          <div className="character-counter">
            {values.text.length} / 10000
          </div>

          {renderErrors('text')}
        </div>

        {serverError && (
          <div className="form-server-error" role="alert">
            {serverError}
          </div>
        )}

        <div className="form-actions">
          <button
            type="submit"
            className="primary-button"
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
