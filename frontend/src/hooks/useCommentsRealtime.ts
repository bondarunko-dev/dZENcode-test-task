import { useCallback, useEffect, useRef, useState } from 'react'

import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr'

import type {
  CommentChangeNotification,
  RealtimeEvent,
  RealtimeListener,
  RealtimeStatus,
  RealtimeSubscribe,
} from '../models/realtime'

export function useCommentsRealtime() {
  const [status, setStatus] =
    useState<RealtimeStatus>('connecting')

  const listeners = useRef(
    new Set<RealtimeListener>(),
  )

  const subscribe: RealtimeSubscribe = useCallback(listener => {
    listeners.current.add(listener)

    return () => {
      listeners.current.delete(listener)
    }
  }, [])

  useEffect(() => {
    let disposed = false

    let retryTimer: ReturnType<typeof setTimeout> | undefined

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/comments')
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build()

    function emit(event: RealtimeEvent) {
      if (disposed) {
        return
      }

      for (const listener of listeners.current) {
        listener(event)
      }
    }

    function handleNotification(
      notification: CommentChangeNotification,
    ) {
      emit({
        kind: 'changed',
        notification,
      })
    }

    function scheduleRetry() {
      if (disposed || retryTimer !== undefined) {
        return
      }

      retryTimer = setTimeout(() => {
        retryTimer = undefined
        void start()
      }, 5000)
    }

    async function start(): Promise<void> {
      if (
        disposed ||
        connection.state !== HubConnectionState.Disconnected
      ) {
        return
      }

      try {
        await connection.start()

        if (disposed) {
          await connection.stop()
          return
        }

        setStatus('connected')

        emit({ kind: 'resync' })
      } catch {
        if (!disposed) {
          setStatus('disconnected')
          scheduleRetry()
        }
      }
    }

    connection.on(
      'CommentChanged',
      handleNotification,
    )

    connection.onreconnecting(() => {
      if (!disposed) {
        setStatus('reconnecting')
      }
    })

    connection.onreconnected(() => {
      if (!disposed) {
        setStatus('connected')

        emit({ kind: 'resync' })
      }
    })

    connection.onclose(() => {
      if (!disposed) {
        setStatus('disconnected')
        scheduleRetry()
      }
    })

    void start()

    return () => {
      disposed = true

      if (retryTimer !== undefined) {
        clearTimeout(retryTimer)
      }

      connection.off(
        'CommentChanged',
        handleNotification,
      )

      void connection.stop().catch(() => undefined)
    }
  }, [])

  return {
    status,
    subscribe,
  }
}
