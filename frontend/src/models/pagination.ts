export interface PagedResult<T> {
  items: readonly T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface CursorPagedResult<T, TCursor> {
  items: readonly T[]
  hasMore: boolean
  nextCursor: TCursor | null
}
