interface LoadingIndicatorProps {
  message?: string
}

export default function LoadingIndicator({
  message = 'Loading...',
}: LoadingIndicatorProps) {
  return (
    <div className="loading-indicator" role="status">
      <span className="loading-spinner" aria-hidden="true" />
      <span>{message}</span>
    </div>
  )
}
