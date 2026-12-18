import { useId, useState } from 'react'

import {
  isSafeHttpUrl,
  MAX_URL_LENGTH,
} from '../../utils/xhtml'

interface LinkDialogProps {
  onInsert: (href: string, title: string) => void
  onCancel: () => void
}

export default function LinkDialog({
  onInsert,
  onCancel,
}: LinkDialogProps) {
  const id = useId()

  const [href, setHref] = useState('')
  const [title, setTitle] = useState('')
  const [error, setError] = useState<string | null>(null)

  function insertLink() {
    const url = href.trim()

    if (!isSafeHttpUrl(url)) {
      setError('Enter a valid HTTP or HTTPS URL.')
      return
    }

    onInsert(url, title.trim())
  }

  return (
    <section
      className="comment-link-panel"
      aria-label="Insert hyperlink"
      onKeyDown={event => {
        if (event.key === 'Escape') {
          event.preventDefault()
          onCancel()
        }

        if (event.key === 'Enter') {
          event.preventDefault()
          insertLink()
        }
      }}
    >
      <div className="form-field">
        <label htmlFor={`${id}-url`}>
          URL *
        </label>

        <input
          id={`${id}-url`}
          type="url"
          placeholder="https://example.com"
          value={href}
          maxLength={MAX_URL_LENGTH}
          aria-invalid={Boolean(error)}
          aria-describedby={
            error ? `${id}-error` : undefined
          }
          onChange={event => {
            setHref(event.target.value)
            setError(null)
          }}
        />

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

      <div className="form-field">
        <label htmlFor={`${id}-title`}>
          Title
        </label>

        <input
          id={`${id}-title`}
          type="text"
          value={title}
          maxLength={500}
          onChange={event => setTitle(event.target.value)}
        />
      </div>

      <div className="form-actions">
        <button
          type="button"
          className="primary-button"
          onClick={insertLink}
        >
          Insert link
        </button>

        <button
          type="button"
          className="secondary-button"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
    </section>
  )
}
