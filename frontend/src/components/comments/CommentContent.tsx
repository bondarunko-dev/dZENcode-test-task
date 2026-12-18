import { useMemo } from 'react'

import { parseXhtml } from '../../utils/xhtml'
import { renderXhtmlNodes } from '../../utils/renderXhtml'

interface CommentContentProps {
  text: string
}

export default function CommentContent({
  text,
}: CommentContentProps) {
  const parsed = useMemo(
    () => parseXhtml(text),
    [text],
  )

  return (
    <div className="comment-text">
      {parsed.valid
        ? renderXhtmlNodes(parsed.nodes)
        : text}
    </div>
  )
}
