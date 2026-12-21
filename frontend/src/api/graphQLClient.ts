import { requestJson } from './httpClient'

interface GraphQLError {
  message: string
  extensions?: {
    code?: string
  }
}

interface GraphQLResponse<T> {
  data?: T | null
  errors?: GraphQLError[]
}

export async function requestGraphQL<T>(
  query: string,
  variables: Record<string, unknown> = {},
  signal?: AbortSignal,
): Promise<T> {
  const response = await requestJson<GraphQLResponse<T>>(
    '/graphql',
    {
      method: 'POST',
      body: JSON.stringify({
        query,
        variables,
      }),
      signal,
    },
  )

  if (response.errors?.length) {
    throw new Error(response.errors[0].message)
  }

  if (response.data === null || response.data === undefined) {
    throw new Error('GraphQL response contains no data.')
  }

  return response.data
}
