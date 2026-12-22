import { useEffect, useRef } from 'react'

import type {
  RealtimeEvent,
  RealtimeSubscribe,
} from '../models/realtime'

const REFRESH_INTERVAL_MS = 2000

export function useRealtimeRefresh(
  subscribe: RealtimeSubscribe | null,
  shouldRefresh: (event: RealtimeEvent) => boolean,
  refresh: () => void,
  isBusy: boolean,
) {
  const callbacks = useRef({
    shouldRefresh,
    refresh,
    isBusy,
  })

  const scheduleRefresh = useRef<(() => void) | null>(null)

  useEffect(() => {
    callbacks.current = {
      shouldRefresh,
      refresh,
      isBusy,
    }

    scheduleRefresh.current?.()
  }, [shouldRefresh, refresh, isBusy])

  useEffect(() => {
    if (subscribe === null) {
      return
    }

    let timer: ReturnType<typeof setTimeout> | undefined
    let pending = false

    function schedule() {
      if (
        !pending ||
        timer !== undefined ||
        callbacks.current.isBusy
      ) {
        return
      }

      timer = setTimeout(() => {
        timer = undefined

        if (!pending || callbacks.current.isBusy) {
          return
        }

        pending = false
        callbacks.current.refresh()
      }, REFRESH_INTERVAL_MS)
    }

    scheduleRefresh.current = schedule

    const unsubscribe = subscribe(event => {
      if (!callbacks.current.shouldRefresh(event)) {
        return
      }

      pending = true
      schedule()
    })

    return () => {
      unsubscribe()
      scheduleRefresh.current = null

      if (timer !== undefined) {
        clearTimeout(timer)
      }
    }
  }, [subscribe])
}
