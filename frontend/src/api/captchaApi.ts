import { requestJson } from './httpClient'
import type { CaptchaChallenge } from '../models/captcha'

export function getCaptcha(
  signal?: AbortSignal,
): Promise<CaptchaChallenge> {
  return requestJson<CaptchaChallenge>(
    '/api/captcha',
    {
      method: 'GET',
      signal,
    },
  )
}
