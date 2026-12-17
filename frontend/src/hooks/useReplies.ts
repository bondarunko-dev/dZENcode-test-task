import {
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react'

import { getReplies } from '../api/commentsApi'
import { getErrorMessage } from '../api/httpClient'

import type {
  CommentDto,
  ReplyCursor,
} from '../models/comment'

interface RepliesState {
  items: readonly CommentDto[]
  nextCursor: ReplyCursor | null
  hasMore: boolean
  isLoaded: boolean
  isLoading: boolean
  error: string | null
}

const INITIAL_STATE: RepliesState = {
  items: [],
  nextCursor: null,
  hasMore: false,
  isLoaded: false,
  isLoading: false,
  error: null,
}

export function useReplies(parentCommentId: number) {
  const [state, setState] =
    useState<RepliesState>(INITIAL_STATE)

  const activeRequest =
    useRef<AbortController | null>(null)

  const lastRequest = useRef<{
    cursor: ReplyCursor | null
    append: boolean
  }>({
    cursor: null,
    append: false,
  })

  useEffect(() => {
    return () => {
      activeRequest.current?.abort()
      activeRequest.current = null
    }
  }, [])

  const loadPage = useCallback(async (
    cursor: ReplyCursor | null,
    append: boolean,
  ): Promise<void> => {
    if (activeRequest.current !== null) {
      return
    }

    const controller = new AbortController()

    activeRequest.current = controller
    lastRequest.current = { cursor, append }

    setState(previous => ({
      ...previous,
      isLoading: true,
      error: null,
    }))

    try {
      const result = await getReplies(
        parentCommentId,
        cursor,
        controller.signal,
      )

      if (controller.signal.aborted) {
        return
      }

      setState(previous => {
        const items = append
          ? [...previous.items, ...result.items]
          : [...result.items]

        const uniqueItems = [
          ...new Map(
            items.map(item => [item.id, item]),
          ).values(),
        ]

        return {
          items: uniqueItems,
          nextCursor: result.nextCursor,
          hasMore: result.hasMore,
          isLoaded: true,
          isLoading: false,
          error: null,
        }
      })
    } catch (error: unknown) {
      if (!controller.signal.aborted) {
        setState(previous => ({
          ...previous,
          isLoading: false,
          error: getErrorMessage(error),
        }))
      }
    } finally {
      if (activeRequest.current === controller) {
        activeRequest.current = null
      }
    }
  }, [parentCommentId])

  const loadInitial = useCallback(() => {
    if (!state.isLoaded) {
      return loadPage(null, false)
    }

    return Promise.resolve()
  }, [state.isLoaded, loadPage])

  const loadMore = useCallback(() => {
    if (state.hasMore && state.nextCursor !== null) {
      return loadPage(state.nextCursor, true)
    }

    return Promise.resolve()
  }, [state.hasMore, state.nextCursor, loadPage])

  const reload = useCallback(() => {
    activeRequest.current?.abort()
    activeRequest.current = null

    return loadPage(null, false)
  }, [loadPage])

  const retry = useCallback(() => {
    const { cursor, append } = lastRequest.current

    return loadPage(cursor, append)
  }, [loadPage])

  return {
    ...state,
    retry,
    loadInitial,
    loadMore,
    reload,
  }
}
