import { renderToStaticMarkup } from 'react-dom/server'
import { expect, it } from 'vitest'
import { CenterMapPanel } from './CenterMapPanel'
import type { Establishment } from '../types'

it('cuenta centros coincidentes por separado y omite coordenadas inválidas al filtrar', () => {
  const rows = [1, 1, null, 91].map((latitude, id) => ({ id: String(id), latitude, longitude: 2 } as Establishment))
  const summary = (centers: Establishment[]) => renderToStaticMarkup(
    <CenterMapPanel centers={centers} open={false} onToggle={() => {}} />,
  )
  expect(summary(rows)).toContain('2 de 4')
  expect(summary(rows.slice(2))).toContain('0 de 2')
})
