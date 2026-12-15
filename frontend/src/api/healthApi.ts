export async function getBackendHealth(
  signal?: AbortSignal,
): Promise<string> {
  const response = await fetch('/health/live', {
    signal,
    cache: 'no-store',
  })

  if (!response.ok) {
    throw new Error(`HTTP error: ${response.status}`)
  }

  return response.text()
}