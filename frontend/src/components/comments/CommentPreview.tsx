import { useMemo } from 'react'

import { parseXhtml } from '../../utils/xhtml'
import { renderXhtmlNodes } from '../../utils/renderXhtml'

interface CommentPreviewProps {
  text: string
}

export default function CommentPreview({
  text,
}: CommentPreviewProps) {
  const parsed = useMemo(
    () => parseXhtml(text),
    [text],
  )

  return (
    <section
      className="comment-preview"
      aria-label="Live preview"
    >
      <h4>Live preview</h4>

      {!text.trim() ? (
        <div className="muted-text">
          Your formatted comment will appear here.
        </div>
      ) : parsed.valid ? (
        <div className="comment-text">
          {renderXhtmlNodes(parsed.nodes)}
        </div>
      ) : (
        <div className="field-error" role="status">
          {parsed.error}
        </div>
      )}
    </section>
  )
}
