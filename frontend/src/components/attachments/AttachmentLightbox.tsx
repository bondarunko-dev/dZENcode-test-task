import { useEffect, useId, useRef, useState } from 'react'

import type { AttachmentDto } from '../../models/attachment'

import {
  getAttachmentContentUrl,
  getAttachmentText,
} from '../../api/attachmentsApi'

import { getErrorMessage } from '../../api/httpClient'

interface AttachmentLightboxProps {
  attachment: AttachmentDto
  onClose: () => void
}

export default function AttachmentLightbox({
  attachment,
  onClose,
}: AttachmentLightboxProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  const [text, setText] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [imageLoaded, setImageLoaded] = useState(false)

  const isText = attachment.contentType === 'text/plain'

  useEffect(() => {
    const dialog = dialogRef.current

    if (!dialog) {
      return
    }

    dialog.showModal()

    return () => {
      if (dialog.open) {
        dialog.close()
      }
    }
  }, [])

  useEffect(() => {
    if (!isText) {
      return
    }

    const controller = new AbortController()

    void getAttachmentText(
      attachment.id,
      controller.signal,
    )
      .then(content => {
        if (!controller.signal.aborted) {
          setText(content)
        }
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) {
          setError(getErrorMessage(reason))
        }
      })

    return () => controller.abort()
  }, [attachment.id, isText])

  const isLoading =
    !error &&
    (isText ? text === null : !imageLoaded)

  return (
    <dialog
      ref={dialogRef}
      className="attachment-lightbox"
      aria-labelledby={titleId}
      onCancel={event => {
        event.preventDefault()
        onClose()
      }}
      onClick={event => {
        if (event.target === event.currentTarget) {
          onClose()
        }
      }}
    >
      <div className="attachment-lightbox-panel">
        <header className="attachment-lightbox-header">
          <h3 id={titleId}>
            {attachment.fileName}
          </h3>

          <button
            type="button"
            className="secondary-button"
            onClick={onClose}
            aria-label="Close attachment"
          >
            Close
          </button>
        </header>

        <div
          className="attachment-lightbox-body"
          aria-busy={isLoading}
        >
          {isLoading && (
            <p className="muted-text" role="status">
              Loading attachment...
            </p>
          )}

          {error && (
            <div className="field-error" role="alert">
              {error}
            </div>
          )}

          {isText && text !== null && (
            <pre className="attachment-text">
              {text}
            </pre>
          )}

          {!isText && !error && (
            <img
              className="attachment-lightbox-image"
              src={getAttachmentContentUrl(attachment.id)}
              alt={attachment.fileName}
              hidden={!imageLoaded}
              onLoad={() => setImageLoaded(true)}
              onError={() =>
                setError('Unable to load the image.')
              }
            />
          )}
        </div>
      </div>
    </dialog>
  )
}
