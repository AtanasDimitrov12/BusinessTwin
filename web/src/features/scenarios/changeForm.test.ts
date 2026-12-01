import { describe, expect, it } from 'vitest'
import type { ChangeDto, ScenarioDto } from '../../api/client'
import { defaultChange, describeChange, fromChangeDto, fromScenarioDto, isComplete, toChangeDto, type ChangeForm } from './changeForm'

const types = ['hire', 'price', 'marketing'] as const

describe('form ↔ API conversion', () => {
  it.each(types)('a %s change survives the round trip unchanged', (type) => {
    const form = defaultChange(type, '42.00')
    expect(fromChangeDto(toChangeDto(form))).toEqual(form)
  })

  it('normalises what the owner typed into plain decimal strings', () => {
    const form: ChangeForm = {
      type: 'hire',
      startMonth: 2,
      hoursPerMonth: '120,5',
      employerCostPerMonth: ' 3500 ',
      rampUpMonths: 3,
      customersPerMonth: { pessimistic: '60', expected: '80', optimistic: '95' },
      newCustomerSharePercent: { pessimistic: '20', expected: '35,5', optimistic: '50' },
    }
    expect(toChangeDto(form)).toEqual({
      type: 'hire',
      startMonth: 2,
      hoursPerMonth: '120.5',
      employerCostPerMonth: '3500',
      rampUpMonths: 3,
      customersPerMonth: { pessimistic: '60', expected: '80', optimistic: '95' },
      newCustomerSharePercent: { pessimistic: '20', expected: '35.5', optimistic: '50' },
    })
  })

  it('keeps the typographic minus of a price effect as a real minus', () => {
    const dto = toChangeDto({ type: 'price', startMonth: 1, newPrice: '45', demandChangePercent: { pessimistic: '−12', expected: '-5', optimistic: '0' } })
    expect(dto.demandChangePercent).toEqual({ pessimistic: '-12', expected: '-5', optimistic: '0' })
  })

  it('sends only the fields of its own change type', () => {
    expect(Object.keys(toChangeDto(defaultChange('marketing'))).sort()).toEqual(['costPerMonth', 'newCustomersPerMonth', 'startMonth', 'type'])
    expect(Object.keys(toChangeDto(defaultChange('price'))).sort()).toEqual(['demandChangePercent', 'newPrice', 'startMonth', 'type'])
  })

  it('fills safe defaults when an older saved plan lacks a field', () => {
    const old: ChangeDto = { type: 'hire', startMonth: 1 }
    expect(fromChangeDto(old)).toMatchObject({ hoursPerMonth: '0', rampUpMonths: 1, customersPerMonth: { pessimistic: '0', expected: '0', optimistic: '0' } })
    expect(fromChangeDto({ type: 'price', startMonth: 3 })).toMatchObject({ newPrice: '0', startMonth: 3 })
    expect(fromChangeDto({ type: 'marketing', startMonth: 1 })).toMatchObject({ costPerMonth: '0' })
  })

  it('reads a saved plan into the builder', () => {
    const saved = { id: 'x', name: 'Plan A', horizonMonths: 24, status: 'saved', createdAt: '2026-01-01', version: 3, changes: [toChangeDto(defaultChange('hire'))] } as ScenarioDto
    expect(fromScenarioDto(saved)).toEqual({ name: 'Plan A', horizonMonths: 24, changes: [defaultChange('hire')] })
  })

  it('suggests the baseline price for a new price change', () => {
    expect(defaultChange('price', '38.50')).toMatchObject({ newPrice: '38.50' })
    expect(defaultChange('price')).toMatchObject({ newPrice: '45' })
  })
})

describe('isComplete: only complete changes are sent for a preview', () => {
  it.each(types)('the default %s change is complete', (type) => expect(isComplete(defaultChange(type))).toBe(true))

  it('an empty or unreadable field makes the change incomplete', () => {
    const hire = defaultChange('hire') as Extract<ChangeForm, { type: 'hire' }>
    expect(isComplete({ ...hire, hoursPerMonth: '' })).toBe(false)
    expect(isComplete({ ...hire, customersPerMonth: { ...hire.customersPerMonth, optimistic: 'abc' } })).toBe(false)
    const price = defaultChange('price') as Extract<ChangeForm, { type: 'price' }>
    expect(isComplete({ ...price, newPrice: '9.000' })).toBe(false)
    const marketing = defaultChange('marketing') as Extract<ChangeForm, { type: 'marketing' }>
    expect(isComplete({ ...marketing, newCustomersPerMonth: { ...marketing.newCustomersPerMonth, pessimistic: '' } })).toBe(false)
  })
})

describe('describeChange', () => {
  const euro = (s: string) => `€${s}`
  it('summarises each change type in one line', () => {
    expect(describeChange(toChangeDto(defaultChange('hire')), euro)).toBe(
      '120 h/month at €3500/month from month 1; 60 / 80 / 95 customers, 20% / 35% / 50% new; full speed after 3 month(s)',
    )
    expect(describeChange(toChangeDto(defaultChange('price', '42')), euro)).toBe('New price €42 from month 1; demand change -12% / -5% / 0%')
    expect(describeChange(toChangeDto(defaultChange('marketing')), euro)).toBe('€500/month from month 1; 0 / 15 / 30 new customers per month')
  })

  it('shows a dash for a missing estimate', () => {
    expect(describeChange({ type: 'marketing', startMonth: 2, costPerMonth: '10' }, euro)).toBe('€10/month from month 2; — new customers per month')
  })
})
