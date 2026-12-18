export const MAX_IMAGE_SIZE = 10 * 1024 * 1024
export const MAX_TEXT_SIZE = 100 * 1024

export const ATTACHMENT_ACCEPT =
  '.jpg,.jpeg,.png,.gif,.txt'

const CONTENT_TYPES: Record<string, string> = {
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.png': 'image/png',
  '.gif': 'image/gif',
  '.txt': 'text/plain',
}

export function validateAttachment(
  file: File,
): string | null {
  const extension = file.name
    .slice(file.name.lastIndexOf('.'))
    .toLowerCase()

  const expectedType = CONTENT_TYPES[extension]

  if (!expectedType) {
    return 'Only JPG, PNG, GIF and TXT files are allowed.'
  }

  if (
    file.name.length > 255 ||
    /[\\/:*?"<>|]/.test(file.name) ||
    file.name.endsWith(' ') ||
    file.name.endsWith('.')
  ) {
    return 'The attachment file name is invalid.'
  }

  if (
    file.type &&
    file.type !== 'application/octet-stream' &&
    file.type.toLowerCase() !== expectedType
  ) {
    return 'The file type does not match its extension.'
  }

  if (file.size === 0) {
    return 'The attachment must not be empty.'
  }

  const isText = extension === '.txt'

  const maxSize = isText
    ? MAX_TEXT_SIZE
    : MAX_IMAGE_SIZE

  if (file.size > maxSize) {
    return isText
      ? 'TXT files must not exceed 100 KB.'
      : 'Images must not exceed 10 MB.'
  }

  return null
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`
  }

  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`
  }

  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}
