import { useCallback, useEffect, useState } from 'react'
import { getComments } from '../api/commentsApi'
import { getErrorMessage } from '../api/httpClient'

import type {
  CommentDto,
  CommentsQuery,
} from '../models/comment'

import type { PagedResult } from '../models/pagination'

export type CommentsState =
  | { status: 'loading' }
  | { status: 'success'; data: PagedResult<CommentDto> }
  | { status: 'error'; message: string }

interface CommentsSnapshot {
  queryKey: string
  requestKey: string
  state: CommentsState
  refreshError: string | null
}

export function useComments(query: CommentsQuery) {
  const { page, sortBy, sortDirection } = query

  const [revision, setRevision] = useState(0)

  const queryKey =
    `${page}:${sortBy}:${sortDirection}`

  const requestKey =
    `${queryKey}:${revision}`

  const [snapshot, setSnapshot] =
    useState<CommentsSnapshot>({
      queryKey: '',
      requestKey: '',
      state: { status: 'loading' },
      refreshError: null,
    })

  const state: CommentsState =
    snapshot.queryKey === queryKey
      ? snapshot.state
      : { status: 'loading' }

  const isRequestPending =
    snapshot.requestKey !== requestKey

  const isRefreshing =
    state.status === 'success' &&
    isRequestPending

  const refreshError =
    snapshot.queryKey === queryKey
      ? snapshot.refreshError
      : null

  const reload = useCallback(() => {
    setRevision(previous => previous + 1)
  }, [])

  useEffect(() => {
    const controller = new AbortController()

    async function load(): Promise<void> {
      try {
        const data = await getComments(
          { page, sortBy, sortDirection },
          controller.signal,
        )

        if (!controller.signal.aborted) {
          setSnapshot({
            queryKey,
            requestKey,
            state: { status: 'success', data },
            refreshError: null,
          })
        }
      } catch (error: unknown) {
        if (!controller.signal.aborted) {
          const message = getErrorMessage(error)

          setSnapshot(previous => {
            if (
              previous.queryKey === queryKey &&
              previous.state.status === 'success'
            ) {
              return {
                ...previous,
                requestKey,
                refreshError: message,
              }
            }

            return {
              queryKey,
              requestKey,
              state: {
                status: 'error',
                message,
              },
              refreshError: null,
            }
          })
        }
      }
    }

    void load()

    return () => {
      controller.abort()
    }
  }, [page, sortBy, sortDirection, queryKey, requestKey])

  return {
    state,
    reload,
    isRefreshing,
    isRequestPending,
    refreshError,
  }
}
