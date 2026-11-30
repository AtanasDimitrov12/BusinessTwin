import { Check, Eye, EyeOff } from 'lucide-react'
import { useState, type ComponentProps } from 'react'
import { passwordRules } from '../../lib/passwordRules'
import { Field } from './Field'

/** A password input with a show/hide button inside it. */
export function PasswordField(props: Omit<ComponentProps<typeof Field>, 'type' | 'trailing'>) {
  const [visible, setVisible] = useState(false)
  return (
    <Field
      {...props}
      type={visible ? 'text' : 'password'}
      spellCheck={false}
      autoCapitalize="none"
      trailing={
        <button
          type="button"
          onClick={() => setVisible(!visible)}
          aria-label={visible ? 'Hide password' : 'Show password'}
          aria-pressed={visible}
          className="grid size-8 place-items-center rounded-full text-muted transition-colors hover:bg-black/[0.05] hover:text-ink"
        >
          {visible ? <EyeOff size={16} aria-hidden /> : <Eye size={16} aria-hidden />}
        </button>
      }
    />
  )
}

/** Live checklist for a new password: each rule ticks as soon as it is met. */
export function PasswordRules({ value }: { value: string }) {
  return (
    <ul className="grid gap-x-4 gap-y-1 rounded-2xl bg-canvas px-4 py-3 sm:grid-cols-2" aria-label="Password rules">
      {passwordRules.map((r) => {
        const met = r.test(value)
        return (
          <li key={r.label} className={`flex items-center gap-2 text-xs transition-colors ${met ? 'text-teal-strong' : 'text-muted'}`}>
            <span
              className={`grid size-4 shrink-0 place-items-center rounded-full transition-colors ${met ? 'bg-teal-strong text-white' : 'border border-black/20'}`}
              aria-hidden
            >
              {met && <Check size={10} strokeWidth={3} />}
            </span>
            {r.label}
            <span className="sr-only">{met ? '(done)' : '(not yet)'}</span>
          </li>
        )
      })}
    </ul>
  )
}
