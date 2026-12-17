import type { CommentDto } from '../../models/comment'
import { formatDateTime } from '../../utils/dateTime'
import CommentTree from './CommentTree'

interface CommentItemProps {
  comment: CommentDto
  depth: number
}

export default function CommentItem({
  comment,
  depth,
}: CommentItemProps) {
  return (
    <article className="comment-item">
      <header className="comment-item-header">
        <strong>{comment.userName}</strong>

        <span className="comment-email">
          {comment.email}
        </span>

        <time dateTime={comment.createdAt}>
          {formatDateTime(comment.createdAt)}
        </time>
      </header>

      {comment.homePage && (
        <div className="comment-homepage">
          {comment.homePage}
        </div>
      )}

      <div className="comment-text">
        {comment.text}
      </div>

      {comment.attachment && (
        <div className="comment-attachment">
          Attachment: {comment.attachment.fileName}
          {' '}({comment.attachment.status})
        </div>
      )}

      <CommentTree
        key={comment.id}
        parentCommentId={comment.id}
        hasReplies={comment.hasReplies}
        depth={depth + 1}
      />
    </article>
  )
}
