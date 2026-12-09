import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider } from 'react-router'

import { Toaster } from '@/components/ui/sonner'
import { queryClient } from '@/lib/queryClient'
import { initTheme } from '@/lib/theme'
import { router } from './routes'
import './index.css'

// Applied before the first paint so a stored dark preference does not show a
// flash of the light sheet.
initTheme()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
      <Toaster />
    </QueryClientProvider>
  </StrictMode>,
)
