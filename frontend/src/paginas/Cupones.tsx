import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ErrorApi } from '../api/cliente'
import {
  cambiarActivoCupon, crearCupon, finDelDia, listarCupones, PORCENTAJE_MAXIMO, PORCENTAJE_MINIMO,
  type CuponInterno,
} from '../funciones/interno/servicio'
import * as T from '../funciones/interno/textos'
import { useTitulo } from '../marco/useTitulo'

const FORMA_CODIGO = /^[A-Z0-9]{3,30}$/

const fecha = (iso: string) =>
  new Date(iso).toLocaleDateString('es-CL', { day: 'numeric', month: 'long', year: 'numeric' })

function estado(c: CuponInterno): string {
  if (!c.activo) return T.ESTADO_INACTIVO
  return c.vigente ? T.ESTADO_VIGENTE : T.ESTADO_VENCIDO
}

const mensajeDe = (e: unknown) => (e instanceof ErrorApi ? e.paraMostrar : 'No se pudo completar la operación.')

/**
 * JQ-28 · /interno/cupones, solo rol administrador (la puerta es SoloSeccion y, de verdad, la API).
 * Listar (API-89), crear (API-90) y activar o desactivar (API-91). No hay borrar, a propósito.
 *
 * La validación de aquí es para avisar antes; la que manda es la de la API (porcentaje 1..100,
 * vencimiento obligatorio y futuro, código único).
 */
export function Cupones() {
  useTitulo(T.TITULO_CUPONES)
  const [cupones, setCupones] = useState<CuponInterno[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const [enCurso, setEnCurso] = useState<string | null>(null)

  const [codigo, setCodigo] = useState('')
  const [porcentaje, setPorcentaje] = useState('')
  const [vence, setVence] = useState('')
  const [descripcion, setDescripcion] = useState('')
  const [errorForm, setErrorForm] = useState<string | null>(null)
  const [creando, setCreando] = useState(false)

  useEffect(() => {
    let vivo = true
    listarCupones()
      .then((l) => { if (vivo) setCupones(l) })
      .catch((e: unknown) => { if (vivo) { setCupones([]); setError(mensajeDe(e)) } })
    return () => { vivo = false }
  }, [])

  async function crear(e: FormEvent) {
    e.preventDefault()
    setAviso(null)
    const cod = codigo.trim().toUpperCase()
    const pct = Number(porcentaje)
    if (!FORMA_CODIGO.test(cod)) return setErrorForm(T.ERROR_CODIGO_CUPON)
    if (!Number.isInteger(pct) || pct < PORCENTAJE_MINIMO || pct > PORCENTAJE_MAXIMO) return setErrorForm(T.ERROR_PORCENTAJE)
    if (!vence) return setErrorForm(T.ERROR_VENCE_CUPON)

    setErrorForm(null)
    setCreando(true)
    try {
      const nuevo = await crearCupon({
        codigo: cod, porcentaje: pct, venceEn: finDelDia(vence), descripcion: descripcion.trim() || null,
      })
      setCupones((l) => [nuevo, ...(l ?? [])])
      setAviso(T.CUPON_CREADO(nuevo.codigo))
      setCodigo(''); setPorcentaje(''); setVence(''); setDescripcion('')
    } catch (err) {
      setErrorForm(mensajeDe(err))
    } finally {
      setCreando(false)
    }
  }

  async function alternar(c: CuponInterno) {
    if (c.activo && !window.confirm(T.CONFIRMAR_DESACTIVAR(c.codigo))) return
    setEnCurso(c.codigo)
    setError(null)
    try {
      const nuevo = await cambiarActivoCupon(c.codigo, !c.activo)
      setCupones((l) => (l ?? []).map((x) => (x.codigo === nuevo.codigo ? nuevo : x)))
    } catch (err) {
      setError(mensajeDe(err))
    } finally {
      setEnCurso(null)
    }
  }

  return (
    <div className="contenedor ficha-pagina mesa-verificacion">
      <h1 className="pagina-titulo">{T.TITULO_CUPONES}</h1>
      <p className="bloque-texto"><Link className="enlace" to="/interno">{T.VOLVER_AL_PANEL}</Link></p>
      <p className="bloque-texto">{T.INTRO_CUPONES}</p>

      <form className="bloque editor" onSubmit={(e) => void crear(e)} noValidate aria-labelledby="c-titulo">
        <h2 id="c-titulo" className="bloque-titulo">{T.TITULO_CREAR_CUPON}</h2>
        <div className="campo">
          <label className="campo-etiqueta" htmlFor="c-codigo">{T.ETIQUETA_CODIGO_CUPON}</label>
          <input id="c-codigo" className="campo-entrada" value={codigo} maxLength={30} autoComplete="off"
            onChange={(e) => setCodigo(e.target.value)} aria-describedby="c-codigo-ayuda" />
          <p id="c-codigo-ayuda" className="letra-chica">{T.AYUDA_CODIGO_CUPON}</p>
        </div>
        <div className="campo">
          <label className="campo-etiqueta" htmlFor="c-porcentaje">{T.ETIQUETA_PORCENTAJE}</label>
          <input id="c-porcentaje" className="campo-entrada" type="number" inputMode="numeric"
            min={PORCENTAJE_MINIMO} max={PORCENTAJE_MAXIMO} step={1} value={porcentaje}
            onChange={(e) => setPorcentaje(e.target.value)} aria-describedby="c-porcentaje-ayuda" />
          <p id="c-porcentaje-ayuda" className="letra-chica">{T.AYUDA_PORCENTAJE}</p>
        </div>
        <div className="campo">
          <label className="campo-etiqueta" htmlFor="c-vence">{T.ETIQUETA_VENCE_CUPON}</label>
          <input id="c-vence" className="campo-entrada" type="date" value={vence} onChange={(e) => setVence(e.target.value)} />
        </div>
        <div className="campo">
          <label className="campo-etiqueta" htmlFor="c-descripcion">{T.ETIQUETA_DESCRIPCION_CUPON}</label>
          <input id="c-descripcion" className="campo-entrada" value={descripcion} maxLength={200}
            onChange={(e) => setDescripcion(e.target.value)} />
        </div>
        {errorForm && <p className="campo-error" role="alert">{errorForm}</p>}
        {aviso && <p className="aviso aviso--bueno" role="status">{aviso}</p>}
        <div className="editor-acciones">
          <button type="submit" className="boton boton--tinta" disabled={creando}>
            {creando ? T.CREANDO_CUPON : T.BOTON_CREAR_CUPON}
          </button>
        </div>
      </form>

      {error && <p className="aviso aviso--malo" role="alert">{error}</p>}
      {cupones === null && <p className="bloque-texto" role="status">{T.CARGANDO_CUPONES}</p>}
      {cupones?.length === 0 && !error && <p className="bloque-texto bloque-vacio" role="status">{T.SIN_CUPONES}</p>}

      {cupones && cupones.length > 0 && (
        <div className="tabla-auditoria" role="region" aria-label={T.TITULO_CUPONES} tabIndex={0}>
          <table>
            <caption className="solo-lector">{T.TITULO_CUPONES}</caption>
            <thead>
              <tr>
                <th scope="col">{T.COL_CODIGO}</th>
                <th scope="col">{T.COL_PORCENTAJE}</th>
                <th scope="col">{T.COL_VENCE}</th>
                <th scope="col">{T.COL_ESTADO}</th>
                <th scope="col">{T.COL_ACCION}</th>
              </tr>
            </thead>
            <tbody>
              {cupones.map((c) => (
                <tr key={c.codigo}>
                  <th scope="row">
                    {c.codigo}
                    {c.descripcion && <span className="letra-chica"><br />{c.descripcion}</span>}
                  </th>
                  <td>{c.porcentaje} %</td>
                  <td>{fecha(c.venceEn)}</td>
                  <td>{estado(c)}</td>
                  <td>
                    <button type="button" className="boton" disabled={enCurso === c.codigo}
                      aria-label={`${c.activo ? T.BOTON_DESACTIVAR : T.BOTON_ACTIVAR} ${c.codigo}`}
                      onClick={() => void alternar(c)}>
                      {c.activo ? T.BOTON_DESACTIVAR : T.BOTON_ACTIVAR}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}
