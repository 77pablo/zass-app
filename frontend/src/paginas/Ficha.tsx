import { useEffect, useRef, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { ErrorApi } from '../api/cliente'
import { fichaPublica, type FichaPublica } from '../funciones/busqueda/servicio'
import { BotonGuardar } from '../funciones/buscador/BotonGuardar'
import { useFavoritos } from '../funciones/buscador/useFavoritos'
import { registrarContacto, type CanalContacto } from '../funciones/resenas/servicio'
import { Icono } from '../marco/Icono'
import { BotonCompartir } from '../marco/BotonCompartir'
import { FichaEsqueleto } from '../marco/Esqueleto'
import { Monograma } from '../marco/Monograma'
import { capitalizar, duracion, etiquetaDeTipo, pesos, reputacion } from '../marco/texto'
import { descripcionDeFicha } from '../marco/seo'
import { useMeta } from '../marco/useMeta'
import { useTitulo } from '../marco/useTitulo'
import { useSesion } from '../sesion/contexto'
import { AgendarHora } from './AgendarHora'
import { GaleriaDeTrabajos } from './GaleriaDeTrabajos'
import { NoEncontrada } from './NoEncontrada'
import { SinContactoPorAhora, SinHorasPorAhora } from './SinSuscripcion'

/** Solo http(s): un `javascript:` en el sitio web de alguien no se vuelve un enlace. */
function enlaceSeguro(url: string): string | null {
  return /^https?:\/\//i.test(url) ? url : null
}

type Estado =
  | { slug: string; tipo: 'ok'; ficha: FichaPublica }
  | { slug: string; tipo: 'no-existe' }
  | { slug: string; tipo: 'error'; mensaje: string }

/**
 * La pieza central del sitio: una persona, como la ve cualquiera. Todo lo que sale aqui es
 * lo que el propio prestador eligio mostrar (la API no manda nada mas), y lo que aun no existe
 * —las reseñas escritas— se dice con claridad en vez de rellenarse.
 */
export function Ficha() {
  const { slug = '' } = useParams()
  // Flujo 4G de CU-12: quien entro o se registro vuelve con el servicio y la hora que habia elegido.
  const [busqueda] = useSearchParams()
  const [estado, setEstado] = useState<Estado | null>(null)
  const [intento, setIntento] = useState(0)
  // El contacto depende de la sesion: al entrar o salir hay que pedir la ficha otra vez, o se quedaria el de antes.
  const { estado: estadoSesion } = useSesion()
  // API-46 una sola vez por ficha y visita: el servidor ya devuelve el contacto abierto, pero
  // cada toque de mas gastaria peticiones del limite sin cambiar nada.
  const registrado = useRef<string | null>(null)
  // CS-08: el boton de guardar. Los hooks van antes de los `return` tempranos de mas abajo.
  const favoritos = useFavoritos()

  useEffect(() => {
    let vigente = true
    fichaPublica(slug)
      .then((ficha) => { if (vigente) setEstado({ slug, tipo: 'ok', ficha }) })
      .catch((e: unknown) => {
        if (!vigente) return
        if (e instanceof ErrorApi && e.estado === 404) setEstado({ slug, tipo: 'no-existe' })
        else setEstado({
          slug, tipo: 'error',
          mensaje: e instanceof ErrorApi ? e.mensaje : 'No pudimos cargar esta ficha.',
        })
      })
    return () => { vigente = false }
  }, [slug, intento, estadoSesion])

  // Un estado de otra ficha (acabas de navegar) cuenta como "cargando", no como la tuya.
  const actual = estado !== null && estado.slug === slug ? estado : null
  const ficha = actual?.tipo === 'ok' ? actual.ficha : null

  useTitulo(ficha ? ficha.nombrePublico : actual?.tipo === 'no-existe' ? 'Ficha no encontrada' : 'Ficha')
  // Al navegar dentro de la app el servidor no interviene: la misma descripcion que pone la Function de la ficha.
  useMeta({
    descripcion: ficha ? descripcionDeFicha(ficha) : undefined,
    noindex: actual?.tipo === 'no-existe',
  })

  if (actual?.tipo === 'no-existe') {
    return (
      <NoEncontrada
        titulo="Esta ficha no existe, o ya no está publicada."
        texto="Puede que la persona la haya pausado. Busca a alguien más de su oficio."
      />
    )
  }

  if (actual?.tipo === 'error') {
    return (
      <div className="contenedor ficha-pagina">
        <p className="aviso-linea" role="alert">
          {actual.mensaje}{' '}
          <button
            type="button" className="enlace"
            onClick={() => { setEstado(null); setIntento((n) => n + 1) }}
          >
            Reintentar
          </button>
        </p>
      </div>
    )
  }

  if (ficha === null) {
    // JQ-24: lo que se ve es la forma de la ficha; la frase queda para el lector de pantalla.
    return (
      <div className="contenedor ficha-pagina">
        {/* El mismo enlace de arriba que la ficha cargada (así no salta), y un h1 para quien llega
            con lector de pantalla: el mismo nombre que la pestaña mientras carga. */}
        <Link to="/buscar" className="volver">
          <Icono nombre="chevron" />Seguir buscando
        </Link>
        <h1 className="solo-lector">Ficha</h1>
        <p className="solo-lector" role="status">Cargando la ficha…</p>
        <FichaEsqueleto />
      </div>
    )
  }

  const principal = ficha.zonas.find((z) => z.esPrincipal)
  const c = ficha.contacto
  const sitio = c.sitioWeb ? enlaceSeguro(c.sitioWeb) : null
  const wasap = c.whatsapp ? c.whatsapp.replace(/\D/g, '') : ''
  const hayContacto = Boolean(c.telefono || wasap || c.correo || sitio)
  // RN-S6-10: la ficha se ve entera, pero sin contactar ni agendar. El servidor ya mando el
  // contacto vacio; aqui solo se DICE, para que no parezca una ficha a medio cargar.
  const alDia = ficha.suscripcionVigente

  /**
   * JQ-5: tocar WhatsApp, llamar o correo deja constancia del contacto (API-46), que es lo que
   * arranca los 7 dias para poder reseñar. Va en segundo plano y sin `preventDefault`: el enlace
   * abre igual, y si el registro falla (cuenta sin rol de buscador, limite de peticiones) no se
   * le dice nada a quien solo queria escribir. El sitio web no cuenta: no es hablar con nadie.
   */
  function alContactar(canal: CanalContacto) {
    if (ficha === null || registrado.current === ficha.id) return
    registrado.current = ficha.id
    void registrarContacto(ficha.id, 'Ficha', canal, { keepalive: true }).catch(() => {})
  }

  return (
    <div className="contenedor ficha-pagina">
      <Link to="/buscar" className="volver">
        <Icono nombre="chevron" />Seguir buscando
      </Link>

      <article className="ficha-rejilla">
          <header className="persona">
            <Monograma nombre={ficha.nombrePublico} tamano="g" foto={ficha.urlFoto} />
            <div>
              <h1>{ficha.nombrePublico}</h1>
              <p className="persona-detalle">
                {[ficha.rubro?.nombre && capitalizar(ficha.rubro.nombre), principal?.nombre]
                  .filter(Boolean).join(' · ')}
              </p>
              <div className="fila-etiquetas">
                {ficha.totalResenas > 0 && (
                  <span className="dato">
                    <Icono nombre="estrella" />{reputacion(ficha.promedioCalificacion, ficha.totalResenas)}
                  </span>
                )}
              </div>
              {/* Como en una app: guardar la ficha o pasársela a alguien por WhatsApp con un toque. */}
              <div className="fila-etiquetas">
                <BotonGuardar
                  perfilId={ficha.id} nombre={ficha.nombrePublico}
                  despues={`/prestadores/${slug}`} favoritos={favoritos}
                />
                <BotonCompartir
                  titulo={`${ficha.nombrePublico} en ZASS!`}
                  texto={[ficha.nombrePublico, ficha.rubro?.nombre && capitalizar(ficha.rubro.nombre), principal?.nombre].filter(Boolean).join(' · ')}
                />
                {favoritos.guardado(ficha.id) && (
                  <Link className="enlace" to="/mis-guardados">Ver tus guardados</Link>
                )}
              </div>
              {favoritos.error && <p className="aviso-linea" role="alert">{favoritos.error}</p>}
            </div>
          </header>

          {/*
            El contacto va justo despues de quien es: en una columna (telefono) se lee la persona y
            enseguida como hablarle, antes del detalle. Decision de Pablo, 17-nov-2026. En el DOM va en
            el mismo orden que en pantalla, asi que el lector de pantalla y el tabulador recorren lo
            mismo que se ve. En escritorio la rejilla lo pone a la derecha (ver .ficha-rejilla en index.css).
          */}
          <aside className="lateral" aria-label="Contacto">
            <div className="lateral-caja">
              <h2>Hablar con {ficha.nombrePublico.split(' ')[0]}</h2>
              {!alDia ? (
                <SinContactoPorAhora nombre={ficha.nombrePublico} />
              ) : ficha.contactoRequiereCorreoVerificado ? (
                /*
                 * Caso distinto del de abajo: esta persona YA tiene cuenta. Pedirle que se cree
                 * una seria absurdo, y es el error facil de cometer aqui.
                 */
                <div className="contacto-cuenta">
                  <p>
                    Te falta un paso: verifica tu correo y vas a poder hablar con{' '}
                    {ficha.nombrePublico.split(' ')[0]}. Te enviamos un enlace cuando creaste tu
                    cuenta; revisa tu bandeja y la carpeta de correo no deseado.
                  </p>
                  <Link className="boton boton--chico" to="/verificar-correo">
                    <Icono nombre="mensaje" />Pedir otro enlace
                  </Link>
                  <p className="letra-chica">
                    Lo pedimos para que nadie junte los contactos de los prestadores con correos
                    inventados.
                  </p>
                </div>
              ) : ficha.contactoRequiereCuenta ? (
                <div className="contacto-cuenta">
                  <p>
                    Para hablar con {ficha.nombrePublico.split(' ')[0]} crea tu cuenta gratis.
                    Toma un minuto y a quien busca nunca se le cobra.
                  </p>
                  <Link className="boton boton--amarillo boton--lleno" to="/crear-cuenta" state={{ despues: `/prestadores/${slug}` }}>
                    <Icono nombre="mensaje" />Crear mi cuenta gratis
                  </Link>
                  <p className="letra-chica">
                    ¿Ya tienes cuenta? <Link to="/entrar" state={{ despues: `/prestadores/${slug}` }}>Entrar</Link>
                  </p>
                </div>
              ) : hayContacto ? (
                <ul className="contacto">
                  {wasap && (
                    <li>
                      <a className="boton boton--amarillo boton--lleno" href={`https://wa.me/${wasap}`} rel="noreferrer noopener" target="_blank" onClick={() => alContactar('Whatsapp')}>
                        <Icono nombre="mensaje" />Escribir por WhatsApp
                      </a>
                    </li>
                  )}
                  {c.telefono && (
                    <li>
                      <a className="boton boton--lleno" href={`tel:${c.telefono.replace(/[^\d+]/g, '')}`} onClick={() => alContactar('Telefono')}>
                        <Icono nombre="telefono" />Llamar · {c.telefono}
                      </a>
                    </li>
                  )}
                  {c.correo && (
                    <li>
                      <a className="boton boton--lleno" href={`mailto:${c.correo}`} onClick={() => alContactar('Correo')}>
                        <Icono nombre="correo" />Escribir un correo
                      </a>
                    </li>
                  )}
                  {sitio && (
                    <li>
                      <a className="boton boton--lleno" href={sitio} rel="noreferrer noopener" target="_blank">
                        <Icono nombre="mundo" />Ver su sitio web
                      </a>
                    </li>
                  )}
                  {/*
                    CS-19: el contacto a la libreta del teléfono (API-07). Solo si hay algo que
                    guardar: una vCard con el puro nombre no sirve. El servidor exige lo mismo que
                    para ver estos botones (sesión y correo verificado), así que el enlace solo
                    aparece donde va a funcionar. No registra un contacto (API-46): guardarlo no
                    es hablar con nadie, igual que abrir el sitio web.
                  */}
                  {(c.telefono || wasap || c.correo) && (
                    <li>
                      <a className="boton" href={`/api/prestadores/${encodeURIComponent(slug)}/vcard`} download>
                        <Icono nombre="persona" />Guardar contacto
                      </a>
                    </li>
                  )}
                </ul>
              ) : (
                <p className="bloque-vacio">
                  Esta persona todavía no publicó cómo contactarla.
                  {/*
                    Sin servicios publicados el calendario dice «todavia no publico sus servicios»:
                    mandar ahi seria mandar a una puerta cerrada, asi que la frase solo sale cuando
                    de verdad hay algo que reservar. Sin «mas arriba» ni «mas abajo»: en el telefono
                    el contacto va ANTES del calendario y en escritorio al lado, asi que ninguna
                    direccion es cierta en los dos.
                  */}
                  {ficha.servicios.length > 0 && ' Puedes pedirle una hora desde su calendario.'}
                </p>
              )}
              {alDia && (
                <p className="letra-chica">
                  Contactar no te cuesta nada: hablas directo con quien te atiende.
                </p>
              )}
            </div>
          </aside>

          <div className="ficha-cuerpo">

          <section className="bloque">
            <h2>Sobre {ficha.nombrePublico.split(' ')[0]}</h2>
            {ficha.descripcion ? (
              <p className="bloque-texto texto-largo">{ficha.descripcion}</p>
            ) : (
              <p className="bloque-texto bloque-vacio">Todavía no escribió nada sobre sí.</p>
            )}
          </section>

          <section className="bloque">
            <h2>Qué ofrece</h2>
            {ficha.servicios.length > 0 ? (
              <ul className="servicios">
                {ficha.servicios.map((s) => (
                  <li key={s.nombre} className="servicio">
                    <strong>{s.nombre}</strong>
                    <span>
                      {duracion(s.duracionMinutos)}
                      {s.precioReferencia !== null && ` · desde ${pesos(s.precioReferencia)}`}
                    </span>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="bloque-texto bloque-vacio">Todavía no publicó sus servicios.</p>
            )}
          </section>

          {/* JQ-18: sin fotos (o con el Esencial, que no las incluye) la seccion no aparece. */}
          <GaleriaDeTrabajos
            nombre={ficha.nombrePublico} oficio={ficha.rubro?.nombre ? capitalizar(ficha.rubro.nombre) : null}
            fotos={ficha.fotosTrabajo ?? []}
          />

          {/*
            Las credenciales van ANTES de agendar, no despues: son la prueba de confianza, y se
            miran para decidir si reservar. Debajo del calendario llegaban cuando ya habia que
            elegir una hora, es decir, demasiado tarde para servir de algo.
          */}
          {ficha.credenciales.length > 0 && (
            <section className="bloque">
              <h2>Credenciales</h2>
              <ul className="credenciales">
                {ficha.credenciales.map((c) => (
                  <li key={`${c.nombre}-${c.obtenidaEn}`}>
                    <Icono nombre="sello" />
                    <div>
                      <strong>{c.nombre}</strong>
                      <small>{[etiquetaDeTipo(c.tipo), c.entidad, c.obtenidaEn.slice(0, 4)].filter(Boolean).join(' · ')}</small>
                      <span className={c.verificada ? 'sello' : 'dato'}>{c.etiqueta}</span>
                    </div>
                  </li>
                ))}
              </ul>
              {/*
                Una etiqueta de confianza sin explicar es una garantia inventada: quien lee
                «Verificada» tiene que poder saber quien verifico y que se miro. Texto propuesto,
                pendiente de que Pablo lo apruebe (regla 12).
              */}
              <p className="credenciales-nota">
                «Verificada» quiere decir que en ZASS! revisamos el documento. «Declarada por el
                usuario» quiere decir que la escribió esta persona y todavía no la hemos revisado.
              </p>
            </section>
          )}

          {alDia ? (
            <AgendarHora
              slug={ficha.slug}
              nombre={ficha.nombrePublico}
              servicios={ficha.servicios}
              elegidoInicial={{ servicio: busqueda.get('servicio'), bloque: busqueda.get('bloque') }}
            />
          ) : (
            <SinHorasPorAhora nombre={ficha.nombrePublico} />
          )}

          <section className="bloque">
            <h2>Dónde atiende</h2>
            {ficha.zonas.length > 0 ? (
              <ul className="zonas">
                {ficha.zonas.map((z) => (
                  <li key={z.nombre} className={z.esPrincipal ? 'zona zona--principal' : 'zona'}>
                    <Icono nombre="pin" />{z.nombre}
                  </li>
                ))}
              </ul>
            ) : (
              <p className="bloque-texto bloque-vacio">Todavía no indicó dónde atiende.</p>
            )}
          </section>

          <section className="bloque">
            <h2>Lo que dicen de {ficha.nombrePublico.split(' ')[0]}</h2>
            {ficha.totalResenas > 0 ? (
              <>
                <p className="nota">
                  {ficha.promedioCalificacion !== null && (
                    <span className="nota-promedio">
                      {ficha.promedioCalificacion.toFixed(1).replace('.', ',')}
                    </span>
                  )}
                  <span className="nota-detalle">
                    {ficha.promedioCalificacion !== null
                      ? `de 5, según ${ficha.totalResenas} ${ficha.totalResenas === 1 ? 'reseña' : 'reseñas'}`
                      : `${ficha.totalResenas} ${ficha.totalResenas === 1 ? 'reseña' : 'reseñas'}. El promedio se muestra desde la tercera.`}
                  </span>
                </p>
                {/*
                  Un promedio sin las reseñas detras es un numero que hay que creer. Quien compara
                  dos personas necesita leer lo que dicen de ellas, no solo cuanto puntuaron.
                */}
                <p className="nota-enlace">
                  <Link className="enlace" to={`/prestadores/${slug}/resenas`}>
                    {ficha.totalResenas === 1 ? 'Leer la reseña' : `Leer las ${ficha.totalResenas} reseñas`}
                  </Link>
                </p>
              </>
            ) : (
              <p className="bloque-texto bloque-vacio">Todavía no tiene reseñas.</p>
            )}
          </section>
          </div>
        </article>
    </div>
  )
}
