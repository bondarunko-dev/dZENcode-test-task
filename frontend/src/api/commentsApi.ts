import { requestJson } from './httpClient'
import { requestGraphQL } from './graphQLClient'

import {
  CommentSortField,
  SortDirection,
} from '../models/comment'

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

const GRAPHQL_SORT_FIELDS: Record<CommentSortField, string> = {
  [CommentSortField.CreatedAt]: 'CREATED_AT',
  [CommentSortField.UserName]: 'USER_NAME',
  [CommentSortField.Email]: 'EMAIL',
}

const GRAPHQL_SORT_DIRECTIONS: Record<SortDirection, string> = {
  [SortDirection.Asc]: 'ASC',
  [SortDirection.Desc]: 'DESC',
}

const COMMENT_FIELDS = `
  id
  parentCommentId
  userName
  email
  homePage
  text
  createdAt
  hasReplies
  attachment {
    id
    fileName
    contentType
    originalSize
    processedSize
    status
  }
`

const GET_COMMENTS = `
  query GetComments(
    $page: Int!
    $sortBy: CommentSortField!
    $sortDirection: SortDirection!
  ) {
    comments(
      page: $page
      sortBy: $sortBy
      sortDirection: $sortDirection
    ) {
      items {
        ${COMMENT_FIELDS}
      }
      page
      pageSize
      totalCount
      totalPages
      hasPreviousPage
      hasNextPage
    }
  }
`

const GET_COMMENT = `
  query GetComment($id: Long!) {
    comment(id: $id) {
      ${COMMENT_FIELDS}
    }
  }
`

const GET_REPLIES = `
  query GetReplies(
    $parentCommentId: Long!
    $cursorCreatedAt: DateTime
    $cursorId: Long
  ) {
    replies(
      parentCommentId: $parentCommentId
      cursorCreatedAt: $cursorCreatedAt
      cursorId: $cursorId
    ) {
      items {
        ${COMMENT_FIELDS}
      }
      hasMore
      nextCursor {
        id
        createdAt
      }
    }
  }
`

export async function getComments(
  query: CommentsQuery,
  signal?: AbortSignal,
): Promise<PagedResult<CommentDto>> {
  const result = await requestGraphQL<{
    comments: PagedResult<CommentDto>
  }>(
    GET_COMMENTS,
    {
      page: query.page,
      sortBy: GRAPHQL_SORT_FIELDS[query.sortBy],
      sortDirection: GRAPHQL_SORT_DIRECTIONS[query.sortDirection],
    },
    signal,
  )

  return result.comments
}

export async function getCommentById(
  id: number,
  signal?: AbortSignal,
): Promise<CommentDto> {
  const result = await requestGraphQL<{
    comment: CommentDto
  }>(
    GET_COMMENT,
    { id },
    signal,
  )

  return result.comment
}

export async function getReplies(
  parentCommentId: number,
  cursor: ReplyCursor | null = null,
  signal?: AbortSignal,
): Promise<CursorPagedResult<CommentDto, ReplyCursor>> {
  const result = await requestGraphQL<{
    replies: CursorPagedResult<CommentDto, ReplyCursor>
  }>(
    GET_REPLIES,
    {
      parentCommentId,
      cursorCreatedAt: cursor?.createdAt ?? null,
      cursorId: cursor?.id ?? null,
    },
    signal,
  )

  return result.replies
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
