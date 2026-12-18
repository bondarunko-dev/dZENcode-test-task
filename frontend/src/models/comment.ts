import type { AttachmentDto } from './attachment'

export interface CommentDto {
  id: number
  parentCommentId: number | null
  userName: string
  email: string
  homePage: string | null
  text: string
  createdAt: string
  hasReplies: boolean
  attachment: AttachmentDto | null
}

export interface CreateCommentRequest {
  userName: string
  email: string
  homePage: string | null
  text: string
  parentCommentId: number | null
  captchaId: string
  captchaAnswer: string
}

export const CommentSortField = {
  CreatedAt: 0,
  UserName: 1,
  Email: 2,
} as const

export type CommentSortField =
  (typeof CommentSortField)[keyof typeof CommentSortField]

export const SortDirection = {
  Asc: 0,
  Desc: 1,
} as const

export type SortDirection =
  (typeof SortDirection)[keyof typeof SortDirection]

export interface CommentsQuery {
  page: number
  sortBy: CommentSortField
  sortDirection: SortDirection
}

export interface ReplyCursor {
  createdAt: string
  id: number
}

export const DEFAULT_COMMENTS_QUERY: CommentsQuery = {
  page: 1,
  sortBy: CommentSortField.CreatedAt,
  sortDirection: SortDirection.Desc,
}
