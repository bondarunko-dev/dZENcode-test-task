import { createContext } from 'react'

import type { RealtimeSubscribe } from '../models/realtime'

export const CommentsRealtimeContext =
  createContext<RealtimeSubscribe | null>(null)
