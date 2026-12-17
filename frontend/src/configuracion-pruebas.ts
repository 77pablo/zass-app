import '@testing-library/jest-dom/vitest'
import { configure } from '@testing-library/react'

// 5 s para findBy*/waitFor, no el 1 s de serie (issue #282). Las paginas cargadas en
// diferido (lazy) tardan mas de 1 s en montar cuando corre la suite entera: un jsdom
// por archivo, mas de 100 archivos. Dos pruebas (Landing en /nueva-portada y la marca
// de sesion con 401) salian en rojo SOLO con la suite completa y en verde solas: el
// DOM del fallo mostraba la pagina todavia en aria-busy. Era el reloj, no la aplicacion,
// igual que el testTimeout de vite.config.ts. Esto no alarga las pruebas que pasan:
// findBy* resuelve en cuanto aparece el elemento.
configure({ asyncUtilTimeout: 5_000 })

// Las pruebas de las Pages Functions corren en entorno `node` (no hay window); las de interfaz, en jsdom.
if (typeof window !== 'undefined') {
  Object.defineProperty(window, 'scrollTo', { value: () => {}, writable: true })
}
