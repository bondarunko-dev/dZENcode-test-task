export interface AttachmentDto {
  id: number
  fileName: string
  contentType: string
  originalSize: number
  processedSize: number | null
  status: string
}
