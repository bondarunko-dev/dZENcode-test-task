import { useCommentsRealtime } from '../hooks/useCommentsRealtime'
import { useRealtimeRefresh } from '../hooks/useRealtimeRefresh'
import { CommentsRealtimeContext } from '../utils/commentsRealtimeContext'
import { useState } from 'react'

import {
  CommentSortField,
  DEFAULT_COMMENTS_QUERY,
  SortDirection,
} from '../models/comment'

import type { CommentsQuery } from '../models/comment'

import { useComments } from '../hooks/useComments'

import CommentsTable from '../components/comments/CommentsTable'
import CommentForm from '../components/comments/CommentForm'
import Pagination from '../components/common/Pagination'
import LoadingIndicator from '../components/common/LoadingIndicator'
import ErrorMessage from '../components/common/ErrorMessage'

export default function CommentsPage() {
  const [query, setQuery] = useState<CommentsQuery>(
    DEFAULT_COMMENTS_QUERY,
  )

  const [showForm, setShowForm] = useState(false)

  const {
    state,
    reload,
    isRefreshing,
    isRequestPending,
    refreshError,
  } = useComments(query)

  const {
    status: realtimeStatus,
    subscribe,
  } = useCommentsRealtime()

  useRealtimeRefresh(
    subscribe,
    event => {
      if (event.kind === 'resync') {
        return true
      }

      const notification = event.notification

      if (
        notification.eventType === 'CommentCreated.v1' &&
        notification.parentCommentId === null
      ) {
        return true
      }

      if (state.status !== 'success') {
        return true
      }

      return state.data.items.some(comment =>
        comment.id === notification.commentId ||
        comment.id === notification.parentCommentId,
      )
    },
    reload,
    isRequestPending,
  )

  function handleSort(field: CommentSortField) {
    setQuery(previous => ({
      page: 1,
      sortBy: field,
      sortDirection:
        previous.sortBy === field
          ? previous.sortDirection === SortDirection.Asc
            ? SortDirection.Desc
            : SortDirection.Asc
          : field === CommentSortField.CreatedAt
            ? SortDirection.Desc
            : SortDirection.Asc,
    }))
  }

  function handlePageChange(page: number) {
    setQuery(previous => ({
      ...previous,
      page,
    }))
  }

  function handleCreated() {
    setShowForm(false)

    setQuery({
      ...DEFAULT_COMMENTS_QUERY,
    })

    reload()
  }

  return (
    <section className="comments-page">
      <div className="comments-toolbar">
        <h2>Discussion</h2>

        <div className="toolbar-actions">
          <span className="muted-text" role="status">
            {realtimeStatus === 'connected'
              ? 'Live'
              : realtimeStatus === 'disconnected'
                ? 'Live unavailable'
                : 'Connecting...'}
          </span>
          <button
            type="button"
            className="primary-button"
            disabled={showForm}
            onClick={() => setShowForm(true)}
          >
            Add comment
          </button>

          <button
            type="button"
            className="secondary-button"
            disabled={state.status === 'loading' || isRefreshing}
            onClick={reload}
          >
            Refresh
          </button>
        </div>
      </div>

      {showForm && (
        <div className="root-comment-form">
          <CommentForm
            parentCommentId={null}
            onCreated={handleCreated}
            onCancel={() => setShowForm(false)}
          />
        </div>
      )}

      {state.status === 'loading' && (
        <LoadingIndicator message="Loading comments..." />
      )}

      {state.status === 'error' && (
        <ErrorMessage
          message={state.message}
          onRetry={reload}
        />
      )}

      {state.status === 'success' && (
        <>
          {refreshError && (
            <ErrorMessage
              message={refreshError}
              onRetry={reload}
            />
          )}

          <CommentsRealtimeContext.Provider value={subscribe}>
            <CommentsTable
              comments={state.data.items}
              query={query}
              onSort={handleSort}
            />
          </CommentsRealtimeContext.Provider>

          <Pagination
            page={state.data.page}
            totalPages={state.data.totalPages}
            totalCount={state.data.totalCount}
            onPageChange={handlePageChange}
          />
        </>
      )}
    </section>
  )
}
