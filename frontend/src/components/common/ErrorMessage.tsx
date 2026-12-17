interface ErrorMessageProps {
  message: string
  onRetry?: () => void
}

export default function ErrorMessage({
  message,
  onRetry,
}: ErrorMessageProps) {
  return (
    <div className="error-message" role="alert">
      <span>{message}</span>

      {onRetry && (
        <button type="button" onClick={onRetry}>
          Retry
        </button>
      )}
    </div>
  )
}
