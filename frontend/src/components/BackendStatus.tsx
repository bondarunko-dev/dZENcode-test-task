import { useBackendHealth } from '../hooks/useBackendHealth'

export default function BackendStatus() {
  const state = useBackendHealth()

  return (
    <div
      className={`backend-status backend-status--${state.status}`}
      role="status"
    >
      Backend status:{' '}

      {state.status === 'loading' && (
        <strong>Checking...</strong>
      )}

      {state.status === 'success' && (
        <strong>{state.value}</strong>
      )}

      {state.status === 'error' && (
        <strong title={state.message}>Unavailable</strong>
      )}
    </div>
  )
}