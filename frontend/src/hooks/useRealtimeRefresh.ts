import { useEffect, useRef } from 'react'

import type {
  RealtimeEvent,
  RealtimeSubscribe,
} from '../models/realtime'

export function useRealtimeRefresh(
  subscribe: RealtimeSubscribe | null,
  shouldRefresh: (event: RealtimeEvent) => boolean,
  refresh: () => void,
) {
  const callbacks = useRef({
    shouldRefresh,
    refresh,
  })

  useEffect(() => {
    callbacks.current = {
      shouldRefresh,
      refresh,
    }
  }, [shouldRefresh, refresh])

  useEffect(() => {
    if (subscribe === null) {
      return
    }

    let timer: ReturnType<typeof setTimeout> | undefined

    const unsubscribe = subscribe(event => {
      if (!callbacks.current.shouldRefresh(event)) {
        return
      }

      if (timer !== undefined) {
        return
      }

      timer = setTimeout(() => {
        timer = undefined

        callbacks.current.refresh()
      }, 250)
    })

    return () => {
      unsubscribe()

      if (timer !== undefined) {
        clearTimeout(timer)
      }
    }
  }, [subscribe])
}
