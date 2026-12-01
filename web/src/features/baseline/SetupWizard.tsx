import { zodResolver } from '@hookform/resolvers/zod'
import { ArrowLeft, ArrowRight, Check } from 'lucide-react'
import { useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useForm, useWatch, type Path } from 'react-hook-form'
import { useNavigate } from 'react-router-dom'
import { z } from 'zod'
import type { BaselineDto, BusinessDto, SourceLabel } from '../../api/client'
import { Button } from '../../components/ui/Button'
import { Field } from '../../components/ui/Field'
import { Logo } from '../../components/ui/Logo'
import { ConflictNote } from '../../components/ui/ConflictNote'
import { Card, InfoBox } from '../../components/ui/primitives'
import { SourceBadge } from '../../components/ui/SourceBadge'
import { SourcePicker } from '../../components/ui/SourcePicker'
import { fetchBusiness, useSaveBusiness } from '../business/business'
import { fetchBaseline, useSaveBaseline } from './baseline'
import { parseTypedNumber } from '../../lib/numberInput'
import { baselineFields, formatField, type BaselineField, type FieldDefinition, type WizardStep } from './fields'

// Decimal values stay strings end to end. parseTypedNumber accepts a decimal comma, rejects thousands
// separators ("9.000" is nine thousand in Dutch, not nine) and normalises to a dot for the API.
const rulesOf = (f: FieldDefinition) => ({ allowNegative: !!f.allowNegative, ...f.rules })
const typedNumber = (f: FieldDefinition) =>
  z.string().superRefine((v, ctx) => {
    const r = parseTypedNumber(v, rulesOf(f))
    if (!r.ok) ctx.addIssue({ code: 'custom', message: r.error })
  })
const normalise = (f: FieldDefinition, v: string) => {
  const r = parseTypedNumber(v, rulesOf(f))
  return r.ok ? r.value : v
}
const source = z.enum(['entered', 'estimated', 'sample'])

const schema = z.object({
  name: z.string().trim().min(1, 'Enter the name of your salon.').max(100),
  staffCount: z.string().regex(/^\d{1,2}$/, 'Use a whole number.').refine((v) => v !== '0' && v !== '00', 'At least 1.'),
  values: z.object(
    Object.fromEntries(baselineFields.map((f) => [f.name, typedNumber(f)])) as Record<BaselineField, ReturnType<typeof typedNumber>>,
  ),
  sources: z.object(Object.fromEntries(baselineFields.map((f) => [f.name, source])) as Record<BaselineField, typeof source>),
})
type FormValues = z.infer<typeof schema>

const steps: { key: 'salon' | WizardStep | 'review'; title: string; intro: string }[] = [
  { key: 'salon', title: 'Your salon', intro: 'Start with the basics. You can change everything later.' },
  { key: 'customers', title: 'Customers and prices', intro: 'Think of a normal month, not your best or worst one.' },
  { key: 'time', title: 'Team time', intro: 'Staff time limits how many customers you can serve, so it is modelled separately from demand.' },
  { key: 'costs', title: 'Costs and cash', intro: 'Fixed costs stay the same however busy you are. Cash shows whether a decision could leave you short.' },
  { key: 'review', title: 'Check your figures', intro: 'This is your baseline: the starting point every decision is compared with.' },
]

function initialValues(business: BusinessDto | null, baseline: BaselineDto | null): FormValues {
  const values = {} as Record<BaselineField, string>
  const sources = {} as Record<BaselineField, SourceLabel>
  for (const f of baselineFields) {
    values[f.name] = baseline ? baseline[f.name] : f.sample
    sources[f.name] = baseline ? (baseline.sources[f.name] ?? 'entered') : 'sample'
  }
  return { name: business?.name ?? '', staffCount: business ? String(business.staffCount) : '4', values, sources }
}

/** Guided setup of business and baseline (BPMN: gather figures → enter baseline). */
export function SetupWizard({ business, baseline }: { business: BusinessDto | null; baseline: BaselineDto | null }) {
  const navigate = useNavigate()
  const [step, setStep] = useState(0)
  const saveBusiness = useSaveBusiness()
  const saveBaseline = useSaveBaseline()
  const queryClient = useQueryClient()
  // The versions these edits started from. Each save sends them; the API refuses a save if another device saved
  // in between (409 edit-conflict). Updated after every successful save so a retry does not conflict with itself.
  const versions = useRef({ business: business?.version, baseline: baseline?.version })
  const [resolving, setResolving] = useState(false)
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: initialValues(business, baseline), mode: 'onTouched' })
  const { errors, isSubmitting } = form.formState
  const sources = useWatch({ control: form.control, name: 'sources' })
  const values = useWatch({ control: form.control, name: 'values' })
  const current = steps[step]
  const sampleCount = baselineFields.filter((f) => sources[f.name] === 'sample').length

  const fieldsOf = (key: string): Path<FormValues>[] =>
    key === 'salon' ? ['name', 'staffCount'] : baselineFields.filter((f) => f.step === key).map((f) => `values.${f.name}` as Path<FormValues>)

  const next = async () => {
    if (await form.trigger(fieldsOf(current.key))) setStep((s) => Math.min(s + 1, steps.length - 1))
  }

  async function saveAll(v: FormValues) {
    const savedBusiness = await saveBusiness.mutateAsync({ name: v.name, staffCount: Number(v.staffCount), version: versions.current.business })
    versions.current.business = savedBusiness?.version
    const normalised = Object.fromEntries(baselineFields.map((f) => [f.name, normalise(f, v.values[f.name])])) as Record<BaselineField, string>
    const savedBaseline = await saveBaseline.mutateAsync({ ...normalised, sources: v.sources, version: versions.current.baseline })
    versions.current.baseline = savedBaseline?.version
    navigate('/app')
  }
  const onSubmit = (e?: React.BaseSyntheticEvent) => form.handleSubmit(saveAll)(e)

  /** After an edit conflict: fetch what is saved now. Either show it (dropping these edits) or save over it. */
  const resolveConflict = async (keepMine: boolean) => {
    setResolving(true)
    try {
      const [latestBusiness, latestBaseline] = await Promise.all([
        queryClient.fetchQuery({ queryKey: ['business'], queryFn: fetchBusiness, staleTime: 0 }),
        queryClient.fetchQuery({ queryKey: ['baseline'], queryFn: fetchBaseline, staleTime: 0 }),
      ])
      versions.current = { business: latestBusiness?.version, baseline: latestBaseline?.version }
      saveBusiness.reset()
      saveBaseline.reset()
      if (keepMine) await onSubmit()
      else form.reset(initialValues(latestBusiness, latestBaseline))
    } finally {
      setResolving(false)
    }
  }

  return (
    <div className="min-h-dvh bg-canvas">
      <header className="material sticky top-0 z-30 border-b border-black/[0.06]">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-4 px-4 py-3 sm:px-6">
          <Logo to={baseline ? '/app' : '/'} />
          <ol className="ml-auto flex items-center gap-2 sm:gap-3" aria-label="Setup steps">
            {steps.map((s, i) => (
              <li key={s.key}>
                <button
                  type="button"
                  onClick={() => i < step && setStep(i)}
                  disabled={i > step}
                  aria-current={i === step ? 'step' : undefined}
                  className={`flex items-center gap-1.5 text-xs font-medium ${i === step ? 'text-accent' : i < step ? 'text-muted hover:text-accent' : 'text-faint'}`}
                >
                  <span
                    className={`flex size-6 items-center justify-center rounded-full border text-[11px] font-semibold ${
                      i === step ? 'border-accent bg-accent text-white' : i < step ? 'border-transparent bg-good-50 text-good' : 'border-black/[0.12] bg-surface'
                    }`}
                  >
                    {i < step ? <Check size={12} /> : i + 1}
                  </span>
                  <span className="hidden md:inline">{s.title}</span>
                </button>
              </li>
            ))}
          </ol>
        </div>
      </header>

      <main className="mx-auto max-w-xl px-4 py-12 sm:px-6 sm:py-16">
        <h1 className="font-display font-extrabold font-stretch-[72%] leading-[0.95] tracking-[-0.015em] text-[2.75rem]">{current.title}</h1>
        <p className="mb-9 mt-3 text-[17px] text-muted">{current.intro}</p>

        <form onSubmit={(e) => onSubmit(e).catch(() => {})} noValidate className="space-y-5">
          {current.key === 'salon' && (
            <>
              <Field label="Salon name" autoComplete="organization" {...form.register('name')} error={errors.name?.message} />
              <Field
                label="People who serve customers"
                hint="Including yourself if you work in the salon."
                inputMode="numeric"
                {...form.register('staffCount')}
                error={errors.staffCount?.message}
              />
              {!baseline && (
                <InfoBox tone="accent">
                  The next steps start with a <strong>sample salon</strong>. Replace each value with your own; until then it stays marked as a sample.
                </InfoBox>
              )}
            </>
          )}

          {baselineFields
            .filter((f) => f.step === current.key)
            .map((f) => (
              <Field
                key={f.name}
                label={f.label}
                hint={f.hint}
                prefix={f.prefix}
                suffix={f.suffix}
                inputMode={f.allowNegative ? 'text' : 'decimal'}
                error={errors.values?.[f.name]?.message}
                aside={
                  <SourcePicker
                    label={`How sure are you about ${f.label}?`}
                    value={sources[f.name]}
                    onChange={(v) => form.setValue(`sources.${f.name}`, v, { shouldDirty: true })}
                  />
                }
                {...form.register(`values.${f.name}`, {
                  onChange: () => {
                    if (form.getValues(`sources.${f.name}`) === 'sample') form.setValue(`sources.${f.name}`, 'entered')
                  },
                })}
              />
            ))}

          {current.key === 'review' && (
            <>
              <Card className="divide-y divide-line-soft">
                <ReviewRow label="Salon" value={form.getValues('name')} />
                <ReviewRow label="People serving customers" value={form.getValues('staffCount')} />
                {baselineFields.map((f) => (
                  <ReviewRow
                    key={f.name}
                    label={f.label}
                    value={parseTypedNumber(values[f.name], rulesOf(f)).ok ? formatField(f, normalise(f, values[f.name])) : values[f.name]}
                    badge={<SourceBadge source={sources[f.name]} />}
                  />
                ))}
              </Card>
              {sampleCount > 0 && (
                <InfoBox tone="amber">
                  {sampleCount} value{sampleCount > 1 ? 's are' : ' is'} still from the sample salon. You can continue and replace them later.
                </InfoBox>
              )}
            </>
          )}

          <ConflictNote
            error={saveBusiness.error ?? saveBaseline.error}
            what="your figures"
            busy={resolving || isSubmitting}
            onLoadLatest={() => resolveConflict(false).catch(() => {})}
            onKeepMine={() => resolveConflict(true).catch(() => {})}
          />

          <div className="flex justify-between pt-4">
            <Button variant="ghost" onClick={() => (step > 0 ? setStep(step - 1) : navigate(baseline ? '/app' : '/'))}>
              <ArrowLeft size={16} /> {step > 0 ? 'Back' : baseline ? 'Cancel' : 'Home'}
            </Button>
            {/* Different keys: otherwise React reuses the same <button> and turns "Continue" into a submit button while
                its click is still being handled, so the browser submits the wizard and skips the review step. */}
            {current.key === 'review' ? (
              <Button key="save" type="submit" disabled={isSubmitting}>
                Save and see my salon <ArrowRight size={16} />
              </Button>
            ) : (
              <Button key="continue" onClick={() => next().catch(() => {})}>
                Continue <ArrowRight size={16} />
              </Button>
            )}
          </div>
        </form>
      </main>
    </div>
  )
}

function ReviewRow({ label, value, badge }: { label: string; value: string; badge?: React.ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-3 px-4 py-3 text-sm">
      <span className="text-muted">{label}</span>
      <span className="flex items-center gap-2 font-mono text-ink">
        {value}
        {badge}
      </span>
    </div>
  )
}
