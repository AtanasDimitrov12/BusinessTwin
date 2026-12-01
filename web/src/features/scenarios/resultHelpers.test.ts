import { describe, expect, it } from 'vitest'
import type { MonthResultDto, SimulationResultDto } from '../../api/client'
import { caseOf, highlightedFor, mapNodes } from './resultHelpers'

const month = (over: Partial<MonthResultDto> = {}): MonthResultDto => ({
  month: 1,
  demand: '400',
  capacity: '480',
  servicesDelivered: '400',
  unservedDemand: '0',
  unusedCapacity: '80',
  utilisation: '0.8333',
  averagePrice: '38',
  revenue: '15200',
  variableCosts: '2000',
  contribution: '13200',
  fixedCosts: '12100',
  monthlyResult: '1100',
  cashAtEnd: '3100',
  cashShortfall: false,
  ...over,
}) as MonthResultDto

describe('mapNodes (business map)', () => {
  it('shows utilisation when every customer is served', () => {
    const nodes = mapNodes(month())
    expect(nodes.served).toEqual({ value: '400', sub: '83% of capacity used' })
    expect(nodes.revenue).toEqual({ value: '€15,200', sub: '400 × €38.00' })
    expect(nodes.result).toEqual({ value: '€1,100', sub: 'per month' })
  })

  it('shows unserved customers when demand is above capacity', () => {
    const nodes = mapNodes(month({ demand: '520', servicesDelivered: '480', unservedDemand: '40', unusedCapacity: '0' }))
    expect(nodes.served.sub).toBe('40 not served')
  })

  it('compares the result with today only when it differs', () => {
    expect(mapNodes(month(), '-250').result.sub).toBe('−€250 vs today')
    expect(mapNodes(month(), '0.00').result.sub).toBe('per month')
  })
})

describe('highlightedFor', () => {
  it('highlights what each decision changes', () => {
    expect(highlightedFor(['price']).sort()).toEqual(['contribution', 'demand', 'result', 'revenue'])
    expect(highlightedFor(['marketing']).sort()).toEqual(['demand', 'fixedCosts', 'result', 'served'])
    expect(highlightedFor(['hire']).sort()).toEqual(['capacity', 'demand', 'fixedCosts', 'result', 'served'])
  })

  it('combines decisions without duplicates', () => {
    const keys = highlightedFor(['hire', 'price', 'marketing'])
    expect(new Set(keys).size).toBe(keys.length)
    expect(keys).toContain('revenue')
    expect(highlightedFor([])).toEqual([])
  })
})

describe('caseOf', () => {
  it('picks the requested case', () => {
    const result = { cases: [{ case: 'pessimistic' }, { case: 'expected' }, { case: 'optimistic' }] } as unknown as SimulationResultDto
    expect(caseOf(result, 'optimistic').case).toBe('optimistic')
  })
})
