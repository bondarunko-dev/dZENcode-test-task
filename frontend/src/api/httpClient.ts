import type { ProblemDetails } from '../models/problemDetails'

export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails | null

  constructor(
    status: number,
    problem: ProblemDetails | null,
  ) {
    super(
      problem?.detail ??
      problem?.title ??
      `HTTP error: ${status}`,
    )

    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }

  get validationErrors(): Record<string, string[]> {
    return this.problem?.errors ?? {}
  }
}

async function readProblemDetails(
  response: Response,
): Promise<ProblemDetails | null> {
  try {
    const contentType =
      response.headers.get('content-type') ?? ''

    if (!contentType.includes('json')) {
      return null
    }

    const value: unknown = await response.json()

    if (
      typeof value === 'object' &&
      value !== null &&
      !Array.isArray(value)
    ) {
      return value as ProblemDetails
    }

    return null
  } catch {
    return null
  }
}

export async function requestJson<T>(
  url: string,
  options: RequestInit = {},
): Promise<T> {
  const headers = new Headers(options.headers)

  headers.set('Accept', 'application/json, application/problem+json')

  if (typeof options.body === 'string') {
    headers.set('Content-Type', 'application/json')
  }

  const response = await fetch(url, {
    ...options,
    headers,
    cache: 'no-store',
  })

  if (!response.ok) {
    const problem = await readProblemDetails(response)

    throw new ApiError(response.status, problem)
  }

  return (await response.json()) as T
}

export function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.message
  }

  if (error instanceof TypeError) {
    return 'Unable to connect to the server.'
  }

  if (error instanceof Error) {
    return error.message
  }

  return 'An unexpected error occurred.'
}
