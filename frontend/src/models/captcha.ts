export interface CaptchaChallenge {
  id: string
  imageBase64: string
  expiresInSeconds: number
}

export const CAPTCHA_LENGTH = 6

export const CAPTCHA_PATTERN =
  /^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{6}$/
