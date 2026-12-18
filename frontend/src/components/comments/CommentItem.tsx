import AttachmentView from '../attachments/AttachmentView'
import CommentContent from './CommentContent'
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

      <CommentContent text={comment.text} />

      {comment.attachment && (
        <AttachmentView attachment={comment.attachment} />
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
