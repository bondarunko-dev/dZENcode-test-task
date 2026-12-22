import { useRealtimeRefresh } from '../../hooks/useRealtimeRefresh'
import { CommentsRealtimeContext } from '../../utils/commentsRealtimeContext'
import { useContext, useState } from 'react'

import { useReplies } from '../../hooks/useReplies'

import type { CommentDto } from '../../models/comment'
import CommentContent from './CommentContent'
import CommentItem from './CommentItem'
import CommentForm from './CommentForm'
import LoadingIndicator from '../common/LoadingIndicator'
import ErrorMessage from '../common/ErrorMessage'

interface CommentTreeProps {
  parentCommentId: number
  hasReplies: boolean
  depth: number
}

export default function CommentTree({
  parentCommentId,
  hasReplies,
  depth,
}: CommentTreeProps) {
  const [expanded, setExpanded] = useState(false)
  const [showForm, setShowForm] = useState(false)
  const [createdReply, setCreatedReply] = useState<CommentDto | null>(null)

  const {
    items,
    hasMore,
    isLoaded,
    isLoading,
    error,
    loadInitial,
    loadMore,
    refreshVisible,
    retry,
  } = useReplies(parentCommentId)

  const subscribe = useContext(CommentsRealtimeContext)

  useRealtimeRefresh(
    subscribe,
    event => {
      if (!expanded) {
        return false
      }

      if (event.kind === 'resync') {
        return true
      }

      const notification = event.notification

      if (
        notification.eventType === 'CommentCreated.v1' &&
        notification.parentCommentId === parentCommentId
      ) {
        return true
      }

      return items.some(comment =>
        comment.id === notification.commentId ||
        comment.id === notification.parentCommentId,
      )
    },
    () => {
      if (expanded) {
        void refreshVisible()
      }
    },
    isLoading,
  )

  const canExpand = hasReplies || createdReply !== null

  function handleToggle() {
    const nextExpanded = !expanded

    setExpanded(nextExpanded)

    if (nextExpanded) {
      if (isLoaded) {
        void refreshVisible()
      } else {
        void loadInitial()
      }
    }
  }

  function handleCreated(comment: CommentDto) {
    setShowForm(false)
    setCreatedReply(comment)
    setExpanded(true)

    void refreshVisible()
  }

  function handleRetry() {
    void retry()
  }

  return (
    <div className="comment-tree">
      <div className="comment-actions">
        <button
          type="button"
          className="text-button"
          disabled={showForm}
          onClick={() => setShowForm(true)}
        >
          Reply
        </button>

        {canExpand && (
          <button
            type="button"
            className="text-button"
            aria-expanded={expanded}
            onClick={handleToggle}
          >
            {expanded ? 'Hide replies' : 'Show replies'}
          </button>
        )}
      </div>

      {showForm && (
        <CommentForm
          parentCommentId={parentCommentId}
          onCreated={handleCreated}
          onCancel={() => setShowForm(false)}
        />
      )}

      {expanded && (
        <div
          className={
            depth < 6
              ? 'comment-children comment-children--indented'
              : 'comment-children'
          }
        >
          {items.map(comment => (
            <CommentItem
              key={comment.id}
              comment={comment}
              depth={depth}
            />
          ))}

          {isLoading && (
            <LoadingIndicator message="Loading replies..." />
          )}

          {error && (
            <ErrorMessage
              message={error}
              onRetry={handleRetry}
            />
          )}

          {isLoaded &&
            !isLoading &&
            !error &&
            items.length === 0 && (
              <p className="muted-text">No replies yet.</p>
            )}

          {hasMore && !error && (
            <button
              type="button"
              className="secondary-button"
              disabled={isLoading}
              onClick={() => void loadMore()}
            >
              Load more replies
            </button>
          )}

          {createdReply !== null &&
            !items.some(comment => comment.id === createdReply.id) && (
              <div className="comment-item" role="status">
                <strong>Your reply was posted successfully.</strong>

                <CommentContent text={createdReply.text} />

                {hasMore && (
                  <p className="muted-text">
                    Load more replies to see it in chronological order.
                  </p>
                )}
              </div>
            )}
        </div>
      )}
    </div>
  )
}
