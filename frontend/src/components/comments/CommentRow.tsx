import CommentContent from './CommentContent'
import { Fragment } from 'react'

import type { CommentDto } from '../../models/comment'
import { formatDateTime } from '../../utils/dateTime'

import CommentTree from './CommentTree'

interface CommentRowProps {
  comment: CommentDto
}

export default function CommentRow({
  comment,
}: CommentRowProps) {
  return (
    <Fragment>
      <tr className="comment-root-row" role="row">
        <td
          className="comment-author-cell"
          role="cell"
          aria-label="User name"
        >
          <strong>{comment.userName}</strong>

          {comment.homePage && (
            <div className="comment-homepage">
              {comment.homePage}
            </div>
          )}
        </td>

        <td
          className="comment-email"
          role="cell"
          aria-label="Email"
        >
          {comment.email}
        </td>

        <td
          className="comment-date"
          role="cell"
          aria-label="Date"
        >
          <time dateTime={comment.createdAt}>
            {formatDateTime(comment.createdAt)}
          </time>
        </td>

        <td
          className="comment-content-cell"
          role="cell"
          aria-label="Comment"
        >
          <CommentContent text={comment.text} />

          {comment.attachment && (
            <div className="comment-attachment">
              Attachment: {comment.attachment.fileName}
              {' '}({comment.attachment.status})
            </div>
          )}
        </td>
      </tr>

      <tr className="comment-replies-row" role="row">
        <td colSpan={4} role="cell">
          <CommentTree
            key={comment.id}
            parentCommentId={comment.id}
            hasReplies={comment.hasReplies}
            depth={1}
          />
        </td>
      </tr>
    </Fragment>
  )
}
