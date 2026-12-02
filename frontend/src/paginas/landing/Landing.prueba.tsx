import { afterEach, describe, expect, it } from 'vitest'
import { MemoryRouter } from 'react-router-dom'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { App } from '../../App'
import { Landing } from './Landing'

afterEach(() => { document.head.innerHTML = '' })

const montar = () => render(<MemoryRouter><Landing /></MemoryRouter>)
const seccion = (id: string) => document.getElementById(id) as HTMLElement

describe('Landing (portada nueva, fase 1)', () => {
  it('se monta en /nueva-portada (cargada aparte) sin la cabecera del sitio (trae la suya)', async () => {
    render(<MemoryRouter initialEntries={['/nueva-portada']}><App /></MemoryRouter>)

    // Se carga en diferido: mientras baja, solo el fondo oscuro de la landing (sin el «Cargando…» claro).
    const cargando = document.querySelector<HTMLElement>('.landing-cargando')
    expect(cargando?.style.background).toMatch(/oklch\(0?\.21 0?\.025 235\)/)
    expect(screen.queryByText('Cargando…')).not.toBeInTheDocument()
    expect(await screen.findByRole('heading', { level: 1, name: /Tu trabajo\s*merece una\s*página propia/ })).toBeInTheDocument()
    // La cabecera y el pie del sitio (Marco) no estan; los de la landing si.
    expect(document.querySelector('header.cabecera')).toBeNull()
    expect(document.querySelector('header.landing-cabecera')).toBeInTheDocument()
    expect(document.querySelectorAll('footer')).toHaveLength(1)
    expect(document.querySelector('footer')).toHaveClass('landing-pie')
  })

  it('«Crear mi perfil» lleva siempre al registro de trabajadores y «Entrar» al login', () => {
    montar()

    const crear = screen.getAllByRole('link', { name: /Crear (mi )?perfil/ })
    expect(crear.length).toBeGreaterThanOrEqual(4)
    for (const a of crear) expect(a).toHaveAttribute('href', '/ofrecer-servicios')

    const entrar = screen.getAllByRole('link', { name: 'Entrar' })
    expect(entrar.length).toBeGreaterThanOrEqual(2)
    for (const a of entrar) expect(a).toHaveAttribute('href', '/entrar')
  })

  it('donde el diseno tenia precio o cupos, enlaza a /planes', () => {
    montar()

    for (const id of ['inicio', 'como-funciona', 'servicios', 'precio', 'preguntas']) {
      const enlaces = within(seccion(id)).getAllByRole('link').map((a) => a.getAttribute('href'))
      expect(enlaces, `la seccion #${id} no enlaza a /planes`).toContain('/planes')
    }
    const pie = document.querySelector('footer') as HTMLElement
    expect(within(pie).getByRole('link', { name: 'Precio' })).toHaveAttribute('href', '/planes')
  })

  it('no muestra cifras de precio ni de cupos, ni nada de Readdy, Pulse o Workspace', () => {
    montar()
    const texto = document.body.textContent ?? ''

    for (const prohibido of [/\$/, /gratis/i, /\d+\s*cupos/i, /readdy/i, /pulse/i, /workspace/i, /natural earth/i, /mercator/i, /\d+,\d+\s*MM/]) {
      expect(texto, `aparece ${prohibido}`).not.toMatch(prohibido)
    }
  })

  it('no trae la pregunta de cancelar la suscripcion', () => {
    montar()
    expect(screen.queryByText(/cancelar/i)).not.toBeInTheDocument()
  })

  it('el pie enlaza a los textos legales que ya existen', () => {
    montar()
    const pie = document.querySelector('footer') as HTMLElement

    expect(within(pie).getByRole('link', { name: 'Términos' })).toHaveAttribute('href', '/terminos')
    expect(within(pie).getByRole('link', { name: 'Privacidad' })).toHaveAttribute('href', '/privacidad')
    expect(within(pie).queryByText(/\bpendiente\b/i)).not.toBeInTheDocument()
  })

  it('pide noindex mientras no reemplace a la portada', () => {
    montar()
    expect(document.head.querySelector<HTMLMetaElement>('meta[name="robots"]')?.content).toBe('noindex, nofollow')
  })

  it('carga Montserrat e Inter solo mientras esta montada', () => {
    const { unmount } = montar()
    const hoja = () => document.head.querySelector('link[rel="stylesheet"][href*="fonts.googleapis.com"]')

    expect(hoja()?.getAttribute('href')).toMatch(/Montserrat/)
    expect(hoja()?.getAttribute('href')).toMatch(/Inter/)
    unmount()
    expect(hoja()).toBeNull()
  })

  it('el ecosistema trae las etiquetas de cada oficio y su boton pausa y reanuda', async () => {
    montar()
    const eco = seccion('ecosistema')

    for (const etiqueta of ['Ø 1/2', '220 V', '480', '24,0 m', 'ZASS! / SISTEMA DE OFICIOS · LA ARAUCANÍA']) {
      expect(eco.textContent, `falta «${etiqueta}»`).toContain(etiqueta)
    }
    const boton = within(eco).getByRole('button', { name: 'Pausar animación' })
    await userEvent.click(boton)
    expect(within(eco).getByRole('button', { name: 'Reanudar animación' })).toBeInTheDocument()
  })

  it('en el ecosistema, tocar un oficio lo resalta con su nombre y tocarlo de nuevo lo apaga', async () => {
    montar()
    const eco = seccion('ecosistema')
    const oficio = eco.querySelector('[data-oficio="Gasfitería"]') as SVGGElement
    const otro = eco.querySelector('[data-oficio="Pintura"]') as SVGGElement

    expect(oficio.querySelector('.landing-of-nombre')?.textContent).toBe('Gasfitería')
    await userEvent.click(oficio)
    expect(oficio).toHaveClass('landing-of--activo')
    await userEvent.click(otro)
    expect(otro).toHaveClass('landing-of--activo')
    expect(oficio).not.toHaveClass('landing-of--activo')
    await userEvent.click(otro)
    expect(otro).not.toHaveClass('landing-of--activo')
  })

  it('«Prepara tu perfil»: al marcar todo aparece el boton para crear el perfil, en las dos versiones', async () => {
    montar()
    const [escritorio, movil] = within(seccion('como-funciona')).getAllByRole('group', { name: 'Prepara tu perfil' })

    expect(within(escritorio).queryByText('Tienes lo necesario.')).not.toBeInTheDocument()
    const casillas = within(escritorio).getAllByRole('checkbox')
    expect(casillas).toHaveLength(4)
    for (const c of casillas.slice(0, 3)) await userEvent.click(c)
    expect(within(escritorio).queryByText('Tienes lo necesario.')).not.toBeInTheDocument()
    await userEvent.click(casillas[3])

    for (const version of [escritorio, movil]) {
      expect(within(version).getByText('Tienes lo necesario.')).toBeInTheDocument()
      expect(within(version).getByRole('link', { name: /Crear mi perfil/ })).toHaveAttribute('href', '/ofrecer-servicios')
    }
  })

  it('el mapa cambia de comuna al tocar un boton', async () => {
    montar()
    const grupo = screen.getByRole('group', { name: 'Comunas iniciales' })

    expect(within(grupo).getByRole('button', { name: 'Temuco' })).toHaveAttribute('aria-pressed', 'true')
    await userEvent.click(within(grupo).getByRole('button', { name: 'Pucón' }))
    expect(within(grupo).getByRole('button', { name: 'Pucón' })).toHaveAttribute('aria-pressed', 'true')
    expect(within(grupo).getByRole('button', { name: 'Temuco' })).toHaveAttribute('aria-pressed', 'false')
    expect(screen.getByText('Comuna seleccionada: Pucón')).toBeInTheDocument()
  })
})
