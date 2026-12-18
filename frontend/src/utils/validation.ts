import { parseXhtml } from './xhtml'
import { CAPTCHA_PATTERN } from '../models/captcha'
import type { CreateCommentRequest } from '../models/comment'

export type CommentFormErrors = Record<string, string[]>

export function validateComment(
  request: CreateCommentRequest,
): CommentFormErrors {
  const errors: CommentFormErrors = {}

  const userName = request.userName.trim()
  const email = request.email.trim()
  const homePage = request.homePage?.trim() ?? ''

  if (!userName) {
    errors.userName = ['User name is required.']
  } else if (!/^[A-Za-z0-9]{1,100}$/.test(userName)) {
    errors.userName = [
      'Use Latin letters and digits only, up to 100 characters.',
    ]
  }

  if (!email) {
    errors.email = ['Email is required.']
  } else if (
    email.length > 255 ||
    !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)
  ) {
    errors.email = ['Enter a valid email address.']
  }

  if (homePage) {
    try {
      const url = new URL(homePage)

      if (
        homePage.length > 2048 ||
        !/^https?:\/\//i.test(homePage) ||
        !['http:', 'https:'].includes(url.protocol) ||
        !url.hostname ||
        url.username ||
        url.password
      ) {
        errors.homePage = ['Enter a valid HTTP or HTTPS URL.']
      }
    } catch {
      errors.homePage = ['Enter a valid HTTP or HTTPS URL.']
    }
  }

  const xhtml = parseXhtml(request.text)

  if (!xhtml.valid) {
    errors.text = [xhtml.error]
  }

  if (!request.captchaId) {
    errors.captchaId = ['CAPTCHA is required.']
  }

  if (!CAPTCHA_PATTERN.test(request.captchaAnswer.trim())) {
    errors.captchaAnswer = [
      'Enter the six characters from the image.',
    ]
  }

  return errors
}
