import { afterEach, describe, expect, it } from 'vitest'
import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { Pie } from '../marco/Pie'
import { Contexto, type EstadoDeSesion, type Usuario } from '../sesion/contexto'
import { Registrarse } from '../funciones/identidad/Registrarse'
import { AvisoDeBorrador } from './AvisoDeBorrador'
import { DatoLegal } from './DatoLegal'
import { Privacidad } from './Privacidad'
import { Terminos } from './Terminos'
import { BORRADOR_LEGAL, estaPendiente, GARANTIAS_TRANSFERENCIA, RESPONSABLE } from './legal'

afterEach(() => { document.head.innerHTML = ''; document.title = '' })

const enRuta = (ui: React.ReactElement) => render(<MemoryRouter>{ui}</MemoryRouter>)

const DENTRO: Usuario = {
  id: 'u1', correo: 'ana@zass.local', nombre: 'Ana', correoVerificado: true, roles: ['usuario'],
}

/** El pie lee la sesion, asi que necesita el contexto: sin el, `useSesion` lanza a proposito. */
const elPie = (estado: EstadoDeSesion = 'fuera', usuario: Usuario | null = null) =>
  render(
    <MemoryRouter>
      <Contexto.Provider value={{ estado, usuario, recargar: async () => {}, salir: async () => {} }}>
        <Pie />
      </Contexto.Provider>
    </MemoryRouter>,
  )

describe.each([
  ['Términos de uso', Terminos],
  ['Política de privacidad', Privacidad],
])('%s', (titulo, Pagina) => {
  it('tiene su titulo, su descripcion y se puede indexar', () => {
    enRuta(<Pagina />)
    expect(screen.getByRole('heading', { level: 1, name: titulo })).toBeInTheDocument()
    expect(document.title).toBe(`${titulo} · ZASS!`)
    expect(document.head.querySelector<HTMLMetaElement>('meta[name="description"]')!.content.length).toBeGreaterThan(40)
    expect(document.head.querySelector('meta[name="robots"]')).toBeNull()
  })

  it('muestra el aviso de borrador arriba, antes del titulo, mientras BORRADOR_LEGAL sea true', () => {
    const { container } = enRuta(<Pagina />)
    // Cuando Pablo cambie la constante a false, el aviso desaparece y esta prueba comprueba eso.
    expect(screen.queryByRole('note') !== null).toBe(BORRADOR_LEGAL)
    if (!BORRADOR_LEGAL) return
    const aviso = screen.getByRole('note')
    expect(aviso).toHaveTextContent('Borrador: pendiente de revisión legal')
    const h1 = container.querySelector('h1')!
    expect(aviso.compareDocumentPosition(h1) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('deja a la vista el dato que falta: responsable y correo de privacidad', () => {
    const { container } = enRuta(<Pagina />)
    expect(container).toHaveTextContent(RESPONSABLE.replace(/[[\]]/g, '') && 'por completar')
    expect(container.querySelectorAll('.legal-pendiente').length).toBeGreaterThan(0)
  })

  it('no promete lo que el producto no tiene', () => {
    const { container } = enRuta(<Pagina />)
    const texto = container.textContent ?? ''
    // «aún no existe» se puede decir; lo que no se puede es afirmar que existe.
    expect(texto).not.toMatch(/pago seguro|garantizamos|verificad[oa]s por ZASS|agenda tu cita|reserva en línea/i)
  })
})

describe('Términos', () => {
  /*
   * Los Terminos decian «el cobro de la mensualidad todavia no esta activo» mientras
   * /planes ya decia el precio y el boton ya tomaba cupos. Dos pantallas publicas
   * contradiciendose, y una de las dos es un documento legal. Esta prueba vigila que no
   * vuelva a pasar: si alguien reescribe los Terminos diciendo que no se cobra, cae.
   */
  it('NO dice que el cobro este inactivo, porque la pagina de planes dice el precio', () => {
    render(<MemoryRouter><Terminos /></MemoryRouter>)

    const texto = document.body.textContent ?? ''
    expect(texto).not.toMatch(/todav[ií]a no est[aá] activo/i)
    expect(texto).toMatch(/primeros 3 meses gratis/i)
    expect(screen.getByRole('link', { name: /planes y precios/i })).toBeInTheDocument()
  })

  it('dice que buscar es gratis y que el profesional paga una mensualidad', () => {
    enRuta(<Terminos />)
    expect(screen.getByText(/Buscar y contactar a alguien no te cuesta nada/)).toBeInTheDocument()
    expect(screen.getByText(/paga una mensualidad/)).toBeInTheDocument()
  })

  it('aclara que hoy no hay credenciales revisadas', () => {
    enRuta(<Terminos />)
    expect(screen.getByText(/todavía no revisa credenciales/)).toBeInTheDocument()
  })

  it('enlaza a la politica de privacidad', () => {
    enRuta(<Terminos />)
    expect(screen.getAllByRole('link', { name: /privacidad/i })[0]).toHaveAttribute('href', '/privacidad')
  })
})

describe('Privacidad', () => {
  it('lista los cinco derechos de la Ley 21.719', () => {
    enRuta(<Privacidad />)
    const seccion = screen.getByRole('heading', { name: /Tus derechos \(Ley 21\.719\)/ })
    expect(seccion).toBeInTheDocument()
    for (const derecho of ['Acceso', 'Rectificación', 'Supresión', 'Oposición', 'Portabilidad'])
      expect(screen.getByText(derecho, { selector: 'strong' })).toBeInTheDocument()
  })

  it('dice que la ubicacion al buscar no se guarda', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText('No la guardamos')).toBeInTheDocument()
  })

  it('nombra las cookies de sesion, que son httpOnly, y la marca local', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText('zass_sesion')).toBeInTheDocument()
    expect(screen.getByText('zass_refresco')).toBeInTheDocument()
    expect(screen.getByText('zass-sesion')).toBeInTheDocument()
    expect(screen.getByText(/httpOnly/)).toBeInTheDocument()
  })

  it('declara que no hay publicidad ni seguimiento de terceros, y avisa de Google Fonts', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText(/No usamos publicidad ni herramientas de seguimiento/)).toBeInTheDocument()
    expect(screen.getByText(/Google Fonts/, { exact: false })).toBeInTheDocument()
  })

  // PR #213: la verificacion en dos pasos guarda una clave y codigos de respaldo; se dice como.
  it('dice que guarda la verificacion en dos pasos y como', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText(/verificación en dos pasos: la clave de tu app de códigos \(cifrada\)/, { exact: false })).toBeInTheDocument()
  })

  it('dice como se guarda la contrasena: solo una huella irreversible', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText(/huella cifrada irreversible/)).toBeInTheDocument()
  })

  it('explica que la direccion no se muestra', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText(/La dirección se guarda cifrada/)).toBeInTheDocument()
  })
})

/*
 * Lo que la politica decia y el sistema no hacia (auditoria T35, 18-nov-2026). Los textos de abajo son
 * PROPUESTOS y esperan a Pablo y a su abogado; lo que se vigila es que la politica no vuelva a decir
 * menos de lo que el sistema guarda. Los literales van escritos a mano, no copiados de legal.ts.
 */
describe('Privacidad: lo que el sistema guarda de verdad', () => {
  it('quien busca: dice que se guarda el contacto, la reseña y la cita, y ya no dice «nada más»', () => {
    enRuta(<Privacidad />)
    const fila = screen.getByRole('rowheader', { name: 'Quien busca' }).closest('tr')!
    expect(fila).not.toHaveTextContent(/nada más/i)
    expect(fila).toHaveTextContent('que lo contactaste, cuándo y por qué medio')
    expect(fila).toHaveTextContent(/Si dejas una reseña/)
    expect(fila).toHaveTextContent(/Si pides una hora/)
  })

  it('nombra a los dos proveedores de correo que el backend sabe usar', () => {
    const { container } = enRuta(<Privacidad />)
    expect(container).toHaveTextContent('Resend (envío de correos, Brasil)')
    expect(container).toHaveTextContent(/Brevo/)
  })

  // Vigila que el parrafo exista y muestre el dato de legal.ts, no que siga vacio: el dia que el abogado
  // llene GARANTIAS_TRANSFERENCIA esta prueba tiene que seguir verde (ver la nota de DatoLegal, abajo).
  it('declara la transferencia internacional y muestra sus garantías', () => {
    enRuta(<Privacidad />)
    const parrafo = screen.getByText(/transferencia internacional de datos/).closest('p')!
    expect(parrafo).toHaveTextContent(/Estados Unidos/)
    expect(parrafo).toHaveTextContent(GARANTIAS_TRANSFERENCIA)
  })
})

describe('AvisoDeBorrador', () => {
  it('no aparece cuando el borrador se da por revisado', () => {
    const { container } = render(<AvisoDeBorrador activo={false} />)
    expect(container).toBeEmptyDOMElement()
  })
})

describe('DatoLegal', () => {
  /*
   * Esta prueba vigila el MECANISMO, no qué dato sigue vacío.
   *
   * Antes afirmaba `estaPendiente(CORREO_PRIVACIDAD) === true`, o sea codificaba que ese
   * hueco seguía sin llenar: se puso roja el día que se llenó (14-nov-2026), y se habría
   * puesto roja otra vez cuando Pablo llene la razón social. Un rojo que aparece porque
   * alguien AVANZÓ no dice nada de nada, y enseña a ignorar los rojos.
   *
   * Lo que sí hay que vigilar está abajo, con literales: que un dato entre corchetes se
   * reconozca como pendiente y uno real no.
   */
  it('resalta lo pendiente y deja limpio lo lleno', () => {
    expect(estaPendiente('[por completar]')).toBe(true)
    expect(estaPendiente('[Razón social y RUT por completar]')).toBe(true)
    expect(estaPendiente('Ejemplo SpA, 76.123.456-7')).toBe(false)
    expect(estaPendiente('somoszaschile@gmail.com')).toBe(false)

    const { container, rerender } = render(<DatoLegal valor="[por completar]" />)
    expect(container.querySelector('.legal-pendiente')).toHaveTextContent('[por completar]')
    rerender(<DatoLegal valor="Ejemplo SpA" />)
    expect(container.querySelector('.legal-pendiente')).toBeNull()
    expect(container).toHaveTextContent('Ejemplo SpA')
  })

  it('un correo lleno se vuelve enlace; uno pendiente, no', () => {
    const { rerender } = render(<DatoLegal valor="privacidad@zass.cl" comoCorreo />)
    expect(screen.getByRole('link', { name: 'privacidad@zass.cl' })).toHaveAttribute('href', 'mailto:privacidad@zass.cl')
    rerender(<DatoLegal valor="[correo de privacidad por completar]" comoCorreo />)
    expect(screen.queryByRole('link')).toBeNull()
  })
})

describe('enlaces a las paginas legales', () => {
  it('el pie lleva a terminos y a privacidad', () => {
    elPie()
    const pie = within(screen.getByRole('contentinfo'))
    expect(pie.getByRole('link', { name: 'Términos de uso' })).toHaveAttribute('href', '/terminos')
    expect(pie.getByRole('link', { name: 'Privacidad' })).toHaveAttribute('href', '/privacidad')
  })

  // D5 del repaso en navegador: el pie le ofrecia «Entrar» y «Crear una cuenta» a quien ya estaba
  // dentro, en la misma pantalla en que la cabecera le ofrece salir.
  it('a quien esta fuera le ofrece entrar y crear una cuenta', () => {
    elPie('fuera')
    const pie = within(screen.getByRole('contentinfo'))
    expect(pie.getByRole('link', { name: 'Entrar' })).toHaveAttribute('href', '/entrar')
    expect(pie.getByRole('link', { name: 'Crear una cuenta' })).toHaveAttribute('href', '/crear-cuenta')
  })

  it('a quien ya entro no le ofrece entrar ni crear una cuenta: le ofrece sus propias paginas', () => {
    elPie('dentro', DENTRO)
    const pie = within(screen.getByRole('contentinfo'))
    expect(pie.queryByRole('link', { name: 'Entrar' })).toBeNull()
    expect(pie.queryByRole('link', { name: 'Crear una cuenta' })).toBeNull()
    expect(pie.getByRole('link', { name: 'Mis citas' })).toHaveAttribute('href', '/mis-citas')
    expect(pie.getByRole('link', { name: 'Ofrecer mis servicios' })).toHaveAttribute('href', '/ofrecer-servicios')
  })

  it('al prestador le ofrece su ficha, no «ofrecer mis servicios»', () => {
    elPie('dentro', { ...DENTRO, roles: ['usuario', 'prestador'] })
    const pie = within(screen.getByRole('contentinfo'))
    expect(pie.getByRole('link', { name: 'Mi ficha' })).toHaveAttribute('href', '/mi-ficha')
    expect(pie.queryByRole('link', { name: 'Ofrecer mis servicios' })).toBeNull()
  })

  // Estilo iPhone, parte 3 (19-nov-2026): el pie se hizo compacto y sin logo. Ningun enlace se pierde:
  // esta es la lista completa de antes, con su destino.
  it('el pie compacto conserva todos sus enlaces, con el mismo destino', () => {
    elPie('fuera')
    const pie = within(screen.getByRole('contentinfo'))
    const esperados: [string, string][] = [
      ['Inicio', '/'], ['Buscar a alguien', '/buscar'], ['Comunas', '/comunas'], ['Oficios', '/oficios'],
      ['Para profesionales', '/profesionales'], ['Planes y precios', '/planes'], ['Entrar', '/entrar'],
      ['Crear una cuenta', '/crear-cuenta'], ['Términos de uso', '/terminos'], ['Privacidad', '/privacidad'],
      ['OpenStreetMap contributors', 'https://www.openstreetmap.org/copyright'],
    ]
    for (const [nombre, a] of esperados) expect(pie.getByRole('link', { name: nombre })).toHaveAttribute('href', a)
    expect(pie.getAllByRole('link')).toHaveLength(esperados.length)
    // Sin el logo: la marca no se repite.
    expect(pie.queryByRole('link', { name: /ZASS!/ })).toBeNull()
  })

  it('mientras no se sabe si hay sesion no parpadea ninguna de las dos', () => {
    elPie('cargando')
    const pie = within(screen.getByRole('contentinfo'))
    expect(pie.queryByRole('link', { name: 'Entrar' })).toBeNull()
    expect(pie.queryByRole('link', { name: 'Mis citas' })).toBeNull()
  })

  it('el registro dice «Al crear tu cuenta aceptas» con enlaces a las dos, en pestaña nueva para no perder el formulario', () => {
    render(<Registrarse alRegistrarse={() => {}} />)
    expect(screen.getByText(/Al crear tu cuenta aceptas los/)).toBeInTheDocument()
    const terminos = screen.getByRole('link', { name: 'Términos de uso' })
    const privacidad = screen.getByRole('link', { name: 'Política de privacidad' })
    expect(terminos).toHaveAttribute('href', '/terminos')
    expect(privacidad).toHaveAttribute('href', '/privacidad')
    for (const a of [terminos, privacidad]) {
      expect(a).toHaveAttribute('target', '_blank')
      expect(a.getAttribute('rel')).toContain('noopener')
    }
  })

  // PR #212: el captcha de Cloudflare recibe la IP al crear una cuenta o pedir el cupo; se dice.
  it('avisa del captcha de Cloudflare (Turnstile) y para qué recibe la IP', () => {
    enRuta(<Privacidad />)
    expect(screen.getByText(/Cloudflare Turnstile/, { exact: false })).toBeInTheDocument()
  })
})
