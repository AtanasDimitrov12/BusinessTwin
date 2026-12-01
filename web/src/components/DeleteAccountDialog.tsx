import { Dialog } from '@base-ui/react/dialog'
import { Trash2, TriangleAlert, X } from 'lucide-react'
import { useRef, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useDeleteAccount } from '../features/auth/auth'
import { Button } from './ui/Button'
import { PasswordField } from './ui/PasswordField'
import { ErrorNote } from './ui/primitives'

/**
 * Sidebar entry + modal to delete the account. Asks for the password again (the API checks it), so a session left
 * open on a shared computer cannot wipe the owner's data with one click.
 */
export function DeleteAccountDialog({ triggerClassName }: { triggerClassName: string }) {
  const [open, setOpen] = useState(false)
  const [password, setPassword] = useState('')
  const [fieldError, setFieldError] = useState<string>()
  const input = useRef<HTMLInputElement | null>(null)
  const remove = useDeleteAccount()
  const navigate = useNavigate()

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault()
    if (!password) {
      setFieldError('Enter your password to confirm.')
      return input.current?.focus()
    }
    const error = await remove.mutateAsync(password).catch(() => undefined)
    if (error === null) return navigate('/')
    if (error) {
      setFieldError(error)
      input.current?.focus()
    }
  }

  return (
    <Dialog.Root
      open={open}
      onOpenChange={(next) => {
        setOpen(next)
        if (!next) {
          setPassword('')
          setFieldError(undefined)
          remove.reset()
        }
      }}
    >
      <Dialog.Trigger className={triggerClassName}>
        <Trash2 size={16} aria-hidden /> Delete account
      </Dialog.Trigger>
      <Dialog.Portal>
        <Dialog.Backdrop className="dialog-backdrop fixed inset-0 z-50 bg-black/35 backdrop-blur-[2px]" />
        <Dialog.Popup
          initialFocus={input}
          className="dialog fixed left-1/2 top-1/2 z-50 max-h-[calc(100dvh-24px)] w-[min(28rem,calc(100vw-24px))] -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-[24px] bg-surface p-6 shadow-lift outline-none sm:p-7"
        >
          <div className="flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="font-display text-2xl font-bold leading-tight">Delete account</Dialog.Title>
              <Dialog.Description className="mt-1 text-sm leading-relaxed text-muted">
                Your salon figures, every plan and every signed-in device are removed. This cannot be undone.
              </Dialog.Description>
            </div>
            <Dialog.Close aria-label="Close" className="-mr-2 -mt-1 grid size-9 shrink-0 place-items-center rounded-full text-muted transition-colors hover:bg-black/[0.05] hover:text-ink">
              <X size={18} aria-hidden />
            </Dialog.Close>
          </div>

          <form onSubmit={(e) => void onSubmit(e)} noValidate className="mt-6 space-y-4">
            <div role="note" className="flex gap-3 rounded-2xl bg-bad-50 px-4 py-3.5 text-sm leading-relaxed text-ink">
              <TriangleAlert size={18} className="mt-0.5 shrink-0 text-bad" aria-hidden />
              <p>To confirm, enter the password you use to sign in.</p>
            </div>
            <PasswordField
              label="Your password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => {
                setPassword(e.target.value)
                setFieldError(undefined)
              }}
              error={fieldError}
              ref={input}
            />
            <ErrorNote error={remove.error} />
            <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
              <Dialog.Close render={<Button variant="ghost" />}>Cancel</Dialog.Close>
              <Button type="submit" variant="danger" disabled={remove.isPending}>
                {remove.isPending ? 'Deleting…' : 'Delete everything'}
              </Button>
            </div>
          </form>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  )
}
