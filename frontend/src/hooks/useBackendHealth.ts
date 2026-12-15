import { useEffect, useState } from 'react'
import { getBackendHealth } from '../api/healthApi'

export type BackendHealthState =
  | { status: 'loading' }
  | { status: 'success'; value: string }
  | { status: 'error'; message: string }

export function useBackendHealth(): BackendHealthState {
  const [state, setState] = useState<BackendHealthState>({
    status: 'loading',
  })

  useEffect(() => {
    const controller = new AbortController()

    async function checkHealth(): Promise<void> {
      try {
        const value = await getBackendHealth(controller.signal)

        if (!controller.signal.aborted) {
          setState({
            status: 'success',
            value,
          })
        }
      } catch (error: unknown) {
        if (controller.signal.aborted) {
          return
        }

        setState({
          status: 'error',
          message:
            error instanceof Error
              ? error.message
              : 'Unknown error',
        })
      }
    }

    void checkHealth()

    return () => {
      controller.abort()
    }
  }, [])

  return state
}