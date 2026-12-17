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
  requestKey: string
  state: CommentsState
}

export function useComments(query: CommentsQuery) {
  const { page, sortBy, sortDirection } = query

  const [revision, setRevision] = useState(0)

  const requestKey =
    `${page}:${sortBy}:${sortDirection}:${revision}`

  const [snapshot, setSnapshot] =
    useState<CommentsSnapshot>({
      requestKey: '',
      state: { status: 'loading' },
    })

  const state: CommentsState =
    snapshot.requestKey === requestKey
      ? snapshot.state
      : { status: 'loading' }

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
            requestKey,
            state: { status: 'success', data },
          })
        }
      } catch (error: unknown) {
        if (!controller.signal.aborted) {
          setSnapshot({
            requestKey,
            state: {
              status: 'error',
              message: getErrorMessage(error),
            },
          })
        }
      }
    }

    void load()

    return () => {
      controller.abort()
    }
  }, [page, sortBy, sortDirection, requestKey])

  return {
    state,
    reload,
  }
}
