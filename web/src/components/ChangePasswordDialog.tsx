import { Dialog } from '@base-ui/react/dialog'
import { zodResolver } from '@hookform/resolvers/zod'
import { Check, KeyRound, TriangleAlert, X } from 'lucide-react'
import { useRef, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { z } from 'zod'
import { useChangePassword, useSessions } from '../features/auth/auth'
import { Button } from './ui/Button'
import { meetsPasswordRules } from '../lib/passwordRules'
import { PasswordField, PasswordRules } from './ui/PasswordField'
import { ErrorNote } from './ui/primitives'

const schema = z
  .object({
    currentPassword: z.string().min(1, 'Enter your current password.'),
    newPassword: z.string().refine(meetsPasswordRules, 'The new password does not meet every rule yet.'),
    repeatPassword: z.string().min(1, 'Type the new password again.'),
  })
  .refine((v) => v.repeatPassword === v.newPassword, { path: ['repeatPassword'], message: 'The two new passwords are not the same.' })
  .refine((v) => v.newPassword !== v.currentPassword, { path: ['newPassword'], message: 'Choose a password that is different from your current one.' })
type Values = z.infer<typeof schema>
const empty: Values = { currentPassword: '', newPassword: '', repeatPassword: '' }

/**
 * Sidebar entry + modal to change the password: current, new, repeat. Base UI Dialog gives focus trapping, Escape,
 * focus return and the aria wiring. On success the modal says what happened (other devices were signed out).
 */
export function ChangePasswordDialog({ triggerClassName }: { triggerClassName: string }) {
  const [open, setOpen] = useState(false)
  const [done, setDone] = useState(false)
  const first = useRef<HTMLInputElement | null>(null)
  const change = useChangePassword()
  const sessions = useSessions()
  const others = (sessions.data ?? []).filter((x) => !x.isCurrent)
  const form = useForm<Values>({ resolver: zodResolver(schema), defaultValues: empty, mode: 'onTouched' })
  const { errors, isSubmitting } = form.formState
  const newPassword = useWatch({ control: form.control, name: 'newPassword' })

  const reset = () => {
    form.reset(empty)
    change.reset()
    setDone(false)
  }

  const onSubmit = form.handleSubmit(async ({ currentPassword, newPassword }) => {
    const fieldErrors = await change.mutateAsync({ currentPassword, newPassword })
    if (!fieldErrors) return setDone(true)
    for (const [field, messages] of Object.entries(fieldErrors)) {
      form.setError(field as keyof Values, { message: messages?.join(' ') })
    }
    if (fieldErrors.currentPassword) form.setFocus('currentPassword')
  })

  // Two checks compare fields: "different from the current one" (shown on the new password) and "the same as the
  // new one" (shown on the repeat). The form only re-validates the field being typed in, so editing one side also
  // re-checks the other, once the owner has filled that one in (no early errors on untouched fields).
  const recheck = (field: 'newPassword' | 'repeatPassword') => () => {
    if (form.getFieldState(field).isTouched || form.getValues(field)) void form.trigger(field)
  }
  const { ref: currentRef, ...currentField } = form.register('currentPassword', { onChange: recheck('newPassword') })

  return (
    <Dialog.Root
      open={open}
      onOpenChange={(next) => {
        setOpen(next)
        if (next) sessions.refetch() // the warning names the devices that will be signed out, so make it current
        else reset()
      }}
    >
      <Dialog.Trigger className={triggerClassName}>
        <KeyRound size={16} aria-hidden /> Change password
      </Dialog.Trigger>
      <Dialog.Portal>
        <Dialog.Backdrop className="dialog-backdrop fixed inset-0 z-50 bg-black/35 backdrop-blur-[2px]" />
        <Dialog.Popup
          initialFocus={done ? undefined : first}
          className="dialog fixed left-1/2 top-1/2 z-50 max-h-[calc(100dvh-24px)] w-[min(28rem,calc(100vw-24px))] -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-[24px] bg-surface p-6 shadow-lift outline-none sm:p-7"
        >
          <div className="flex items-start justify-between gap-4">
            <div>
              <Dialog.Title className="font-display text-2xl font-bold leading-tight">
                {done ? 'Password changed' : 'Change password'}
              </Dialog.Title>
              <Dialog.Description className="mt-1 text-sm leading-relaxed text-muted">
                {done
                  ? 'Use your new password next time you sign in.'
                  : 'Enter your current password, then choose a new one.'}
              </Dialog.Description>
            </div>
            <Dialog.Close aria-label="Close" className="-mr-2 -mt-1 grid size-9 shrink-0 place-items-center rounded-full text-muted transition-colors hover:bg-black/[0.05] hover:text-ink">
              <X size={18} aria-hidden />
            </Dialog.Close>
          </div>

          {done ? (
            <div className="mt-6">
              <div className="flex items-center gap-3 rounded-2xl bg-swatch-mint px-4 py-3.5">
                <span className="grid size-8 shrink-0 place-items-center rounded-full bg-teal-strong text-white">
                  <Check size={16} aria-hidden />
                </span>
                <p className="text-sm text-ink">Your password is updated. Every other device has been signed out.</p>
              </div>
              <div className="mt-6 flex justify-end">
                <Dialog.Close render={<Button />}>Done</Dialog.Close>
              </div>
            </div>
          ) : (
            <form onSubmit={(e) => onSubmit(e).catch(() => {})} noValidate className="mt-6 space-y-4">
              <PasswordField
                label="Current password"
                autoComplete="current-password"
                error={errors.currentPassword?.message}
                {...currentField}
                ref={(el) => {
                  currentRef(el)
                  first.current = el
                }}
              />
              <PasswordField label="New password" autoComplete="new-password" error={errors.newPassword?.message} {...form.register('newPassword', { onChange: recheck('repeatPassword') })} />
              <PasswordRules value={newPassword} />
              <PasswordField
                label="Repeat new password"
                autoComplete="new-password"
                error={errors.repeatPassword?.message}
                {...form.register('repeatPassword')}
              />

              <SignOutWarning devices={others.map((x) => x.device)} />
              <ErrorNote error={change.error} />

              <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
                <Dialog.Close render={<Button variant="ghost" />}>Cancel</Dialog.Close>
                <Button type="submit" disabled={isSubmitting}>
                  {isSubmitting ? 'Changing…' : others.length > 0 ? 'Change and sign out others' : 'Change password'}
                </Button>
              </div>
            </form>
          )}
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  )
}

/**
 * Shown before the owner submits: a new password signs out every other device. Names them when there are any,
 * so the owner knows exactly what will happen (e.g. a partner's phone that shares the account).
 */
function SignOutWarning({ devices }: { devices: string[] }) {
  return (
    <div role="note" className="flex gap-3 rounded-2xl bg-swatch-peach px-4 py-3.5 text-sm leading-relaxed text-ink">
      <TriangleAlert size={18} className="mt-0.5 shrink-0 text-coral-strong" aria-hidden />
      <div className="min-w-0">
        {devices.length === 0 ? (
          <p>
            <strong className="font-semibold">Other devices will be signed out.</strong> Any other phone or computer signed in to this account will
            need the new password. You stay signed in here.
          </p>
        ) : (
          <>
            <p>
              <strong className="font-semibold">
                {devices.length === 1 ? '1 other device will be signed out' : `${devices.length} other devices will be signed out`}
              </strong>{' '}
              and will need the new password. You stay signed in here.
            </p>
            <ul className="mt-1.5 list-disc space-y-0.5 pl-5 text-ink/80">
              {devices.map((d, i) => (
                <li key={i}>{d}</li>
              ))}
            </ul>
          </>
        )}
      </div>
    </div>
  )
}
