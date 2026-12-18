import { useId, useRef } from 'react'

import {
  ATTACHMENT_ACCEPT,
  formatFileSize,
} from '../../utils/attachmentValidation'

import '../../styles/attachments.css'

interface AttachmentFieldProps {
  file: File | null
  disabled: boolean
  error?: string
  onChange: (file: File | null) => void
}

export default function AttachmentField({
  file,
  disabled,
  error,
  onChange,
}: AttachmentFieldProps) {
  const id = useId()
  const inputRef = useRef<HTMLInputElement>(null)

  function removeFile() {
    if (inputRef.current) {
      inputRef.current.value = ''
    }

    onChange(null)
  }

  return (
    <div className="form-field attachment-field">
      <label htmlFor={id}>
        Attachment (optional)
      </label>

      <input
        ref={inputRef}
        id={id}
        type="file"
        accept={ATTACHMENT_ACCEPT}
        disabled={disabled}
        aria-invalid={Boolean(error)}
        aria-describedby={`${id}-hint${error ? ` ${id}-error` : ''}`}
        onChange={event =>
          onChange(event.target.files?.[0] ?? null)
        }
      />

      <div
        id={`${id}-hint`}
        className="attachment-hint"
      >
        JPG, PNG, GIF up to 10 MB. TXT up to 100 KB.
        One file per comment.
      </div>

      {file && (
        <div className="attachment-selection">
          <span>
            {file.name} ({formatFileSize(file.size)})
          </span>

          <button
            type="button"
            className="secondary-button"
            disabled={disabled}
            onClick={removeFile}
          >
            Remove
          </button>
        </div>
      )}

      {error && (
        <div
          id={`${id}-error`}
          className="field-error"
          role="alert"
        >
          {error}
        </div>
      )}
    </div>
  )
}
