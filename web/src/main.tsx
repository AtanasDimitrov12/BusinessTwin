import '@fontsource-variable/archivo/wdth.css'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { retryDelay, shouldRetry } from './api/client'
import App from './App.tsx'
import { ErrorBoundary } from './components/ErrorBoundary'
import './index.css'

// Refetch on focus: coming back to a tab shows what was saved on another device meanwhile. Edit forms copy their
// values when they open, so a refetch never overwrites what the owner is typing (saves are version-checked).
// Reads retry transient failures with backoff (a sleeping API host, a database scaling up); saves never retry.
const queryClient = new QueryClient({
  defaultOptions: {
    queries: { staleTime: 30_000, refetchOnWindowFocus: true, retry: shouldRetry, retryDelay },
    mutations: { retry: false },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <ErrorBoundary>
          <App />
        </ErrorBoundary>
      </BrowserRouter>
    </QueryClientProvider>
  </StrictMode>,
)
