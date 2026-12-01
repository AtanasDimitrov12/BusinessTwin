import { Component, type ErrorInfo, type ReactNode } from 'react'

/**
 * Last line of defence: if a screen throws while rendering (a bug, or data the screen did not expect), the owner sees
 * a short message and a way out instead of a blank page. Saved data is never affected: everything is on the server.
 */
export class ErrorBoundary extends Component<{ children: ReactNode }, { error: Error | null }> {
  state = { error: null as Error | null }

  static getDerivedStateFromError(error: Error) {
    return { error }
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Screen crashed', error, info.componentStack)
  }

  render() {
    if (!this.state.error) return this.props.children
    return (
      <div role="alert" className="flex min-h-dvh items-center justify-center px-4">
        <div className="max-w-md text-center">
          <h1 className="font-display text-3xl font-bold">Something went wrong on this screen</h1>
          <p className="mt-3 text-muted">Your figures and plans are saved and safe. Reloading usually fixes this.</p>
          <div className="mt-6 flex justify-center gap-2">
            <button type="button" onClick={() => window.location.reload()} className="rounded-full bg-ink px-5 py-2.5 font-semibold text-white">
              Reload
            </button>
            <a href="/app" className="rounded-full bg-black/[0.055] px-5 py-2.5 font-semibold text-ink">
              Go to my salon
            </a>
          </div>
        </div>
      </div>
    )
  }
}
