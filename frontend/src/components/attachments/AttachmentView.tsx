import { useState } from 'react'

import type { AttachmentDto } from '../../models/attachment'
import { formatFileSize } from '../../utils/attachmentValidation'

import AttachmentLightbox from './AttachmentLightbox'

import '../../styles/attachments.css'

interface AttachmentViewProps {
  attachment: AttachmentDto
}

export default function AttachmentView({
  attachment,
}: AttachmentViewProps) {
  const [isOpen, setIsOpen] = useState(false)

  const isReady = attachment.status === 'Ready'
  const isFailed = attachment.status === 'Failed'

  const size = attachment.processedSize ??
    attachment.originalSize

  return (
    <div className="comment-attachment attachment-view">
      <div className="attachment-details">
        <strong>{attachment.fileName}</strong>

        <span className="attachment-hint">
          {formatFileSize(size)}
        </span>
      </div>

      {isReady ? (
        <button
          type="button"
          className="text-button"
          onClick={() => setIsOpen(true)}
        >
          View attachment
        </button>
      ) : (
        <span
          className={
            isFailed
              ? 'attachment-status attachment-status--failed'
              : 'attachment-status'
          }
          role="status"
        >
          {isFailed
            ? 'Processing failed'
            : 'Processing attachment...'}
        </span>
      )}

      {isOpen && isReady && (
        <AttachmentLightbox
          key={attachment.id}
          attachment={attachment}
          onClose={() => setIsOpen(false)}
        />
      )}
    </div>
  )
}
