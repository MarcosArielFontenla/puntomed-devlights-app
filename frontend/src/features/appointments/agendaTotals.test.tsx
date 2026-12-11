import { renderToStaticMarkup } from 'react-dom/server'
import { expect, it } from 'vitest'
import { readTotals, TotalsView } from './components/AgendaTotals'

it('muestra ambos totales y un día vacío muestra ceros', () => {
  const full = renderToStaticMarkup(<TotalsView totals={{ confirmed: 3, cancelled: 2 }} />)
  expect(full).toContain('Confirmados: <strong')
  expect(full).toContain('>3</strong>')
  expect(full).toContain('>2</strong>')

  const empty = renderToStaticMarkup(<TotalsView totals={{ confirmed: 0, cancelled: 0 }} />)
  expect(empty.match(/>0<\/strong>/g)).toHaveLength(2)
})

it('solo acepta dos enteros no negativos', () => {
  expect(readTotals({ confirmed: 2, cancelled: 0 })).toEqual({ confirmed: 2, cancelled: 0 })
  expect(readTotals({ confirmed: -1, cancelled: 0 })).toBeNull()
  expect(readTotals({ confirmed: 1.5, cancelled: 0 })).toBeNull()
  expect(readTotals({ confirmed: '2', cancelled: 0 })).toBeNull()
  expect(readTotals({ confirmed: 1 })).toBeNull()
  expect(readTotals(null)).toBeNull()
  expect(readTotals([])).toBeNull()
})