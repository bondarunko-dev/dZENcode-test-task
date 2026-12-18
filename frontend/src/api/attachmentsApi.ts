export function getAttachmentContentUrl(
  id: number,
): string {
  return `/api/attachments/${id}/content`
}

export async function getAttachmentText(
  id: number,
  signal?: AbortSignal,
): Promise<string> {
  const response = await fetch(
    getAttachmentContentUrl(id),
    {
      signal,
      cache: 'no-store',
      headers: {
        Accept: 'text/plain',
      },
    },
  )

  if (!response.ok) {
    if (response.status === 409) {
      throw new Error('The attachment is not ready.')
    }

    if (response.status === 503) {
      throw new Error('Attachment storage is unavailable.')
    }

    throw new Error(
      `Unable to load attachment (${response.status}).`,
    )
  }

  const contentType =
    response.headers.get('content-type') ?? ''

  if (!contentType.toLowerCase().startsWith('text/plain')) {
    throw new Error('Unexpected attachment content type.')
  }

  return response.text()
}
