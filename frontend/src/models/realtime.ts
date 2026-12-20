export type CommentEventType =
  | 'CommentCreated.v1'
  | 'AttachmentUploaded.v1'
  | 'AttachmentProcessed.v1'
  | 'AttachmentProcessingFailed.v1'

export interface CommentChangeNotification {
  eventId: string
  eventType: CommentEventType
  commentId: number
  occurredAt: string
  parentCommentId: number | null
  attachmentId: number | null
}

export type RealtimeEvent =
  | {
      kind: 'changed'
      notification: CommentChangeNotification
    }
  | { kind: 'resync' }

export type RealtimeStatus =
  | 'connecting'
  | 'connected'
  | 'reconnecting'
  | 'disconnected'

export type RealtimeListener =
  (event: RealtimeEvent) => void

export type RealtimeSubscribe =
  (listener: RealtimeListener) => () => void
