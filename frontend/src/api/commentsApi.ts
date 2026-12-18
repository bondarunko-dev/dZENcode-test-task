import { requestJson } from './httpClient'

import type {
  CommentDto,
  CommentsQuery,
  CreateCommentRequest,
  ReplyCursor,
} from '../models/comment'

import type {
  PagedResult,
  CursorPagedResult,
} from '../models/pagination'

const BASE_URL = '/api/comments'

export function getComments(
  query: CommentsQuery,
  signal?: AbortSignal,
): Promise<PagedResult<CommentDto>> {
  const params = new URLSearchParams({
    page: String(query.page),
    sortBy: String(query.sortBy),
    sortDirection: String(query.sortDirection),
  })

  return requestJson<PagedResult<CommentDto>>(
    `${BASE_URL}?${params.toString()}`,
    { signal },
  )
}

export function getCommentById(
  id: number,
  signal?: AbortSignal,
): Promise<CommentDto> {
  return requestJson<CommentDto>(
    `${BASE_URL}/${id}`,
    { signal },
  )
}

export function getReplies(
  parentCommentId: number,
  cursor: ReplyCursor | null = null,
  signal?: AbortSignal,
): Promise<CursorPagedResult<CommentDto, ReplyCursor>> {
  const params = new URLSearchParams()

  if (cursor !== null) {
    params.set('cursorCreatedAt', cursor.createdAt)
    params.set('cursorId', String(cursor.id))
  }

  const queryString = params.toString()

  const url = queryString
    ? `${BASE_URL}/${parentCommentId}/replies?${queryString}`
    : `${BASE_URL}/${parentCommentId}/replies`

  return requestJson<CursorPagedResult<CommentDto, ReplyCursor>>(
    url,
    { signal },
  )
}

export function createComment(
  request: CreateCommentRequest,
  signal?: AbortSignal,
  attachment?: File | null,
): Promise<CommentDto> {
  if (attachment) {
    const formData = new FormData()

    formData.append('userName', request.userName)
    formData.append('email', request.email)
    formData.append('text', request.text)
    formData.append('captchaId', request.captchaId)
    formData.append('captchaAnswer', request.captchaAnswer)

    if (request.homePage !== null) {
      formData.append('homePage', request.homePage)
    }

    if (request.parentCommentId !== null) {
      formData.append(
        'parentCommentId',
        String(request.parentCommentId),
      )
    }

    formData.append(
      'attachment',
      attachment,
      attachment.name,
    )

    return requestJson<CommentDto>(
      BASE_URL,
      {
        method: 'POST',
        body: formData,
        signal,
      },
    )
  }

  return requestJson<CommentDto>(
    BASE_URL,
    {
      method: 'POST',
      body: JSON.stringify(request),
      signal,
    },
  )
}
