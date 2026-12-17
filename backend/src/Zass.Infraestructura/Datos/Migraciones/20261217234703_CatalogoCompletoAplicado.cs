using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zass.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// Aplica de verdad el catalogo completo del PR #257: 36 rubros (ids 6-41) y 263 servicios
    /// (ids 601-4104).
    ///
    /// <para>
    /// La migracion de ese PR, <c>20261204160000_CatalogoCompleto</c>, se escribio sin
    /// <c>[DbContext]</c>, sin <c>[Migration]</c> y sin <c>.Designer.cs</c>, asi que EF nunca la
    /// descubrio: no se aplico en el CI ni en ninguna base. Esta la reemplaza (el archivo
    /// huerfano se borra en el mismo cambio) con los MISMOS datos, copiados fielmente, salvo una
    /// correccion: el servicio 1406 «Soldadura MIG, TIG y arco» traia la clave
    /// «soldadura mig tig y arco», y Texto.ClaveDeNombre da «soldadura mig, tig y arco».
    /// </para>
    ///
    /// <para>
    /// Escrita a mano sobre una migracion vacia: el MODELO no cambia (solo datos), y el
    /// snapshot tampoco. Todo es SQL idempotente (<c>ON CONFLICT DO NOTHING</c>, sin destino,
    /// para que no falle ni por el id ni por el unico <c>ux_servicio_rubro_nombre</c> ni por el
    /// codigo del rubro): si una base ya tenia parte del catalogo, aplicar esto no falla ni
    /// duplica. La contracara: una fila que ya ocupaba un id de estos se deja como esta, sin
    /// avisar (ver el reporte del PR).
    /// </para>
    /// </summary>
    public partial class CatalogoCompletoAplicado : Migration
    {
        /// <summary>Rubros 6-41, con id explicito (rubros.id es smallint sin identidad).</summary>
        internal const string SqlRubros = @"
INSERT INTO rubros (id, activo, codigo, icono, nombre) VALUES
    (6, true, 'electricidad', 'rayo', 'Electricidad'),
    (7, true, 'gasfiteria', 'gota', 'Gasfitería'),
    (8, true, 'pintura', 'brocha', 'Pintura y revestimientos'),
    (9, true, 'carpinteria', 'sierra', 'Carpintería y muebles'),
    (10, true, 'albanileria', 'ladrillo', 'Albañilería y obra menor'),
    (11, true, 'techumbre', 'casa', 'Techumbre e impermeabilización'),
    (12, true, 'pisos', 'cuadricula', 'Pisos y revestimientos'),
    (13, true, 'climatizacion', 'temperatura', 'Climatización y refrigeración'),
    (14, true, 'soldadura', 'fuego', 'Soldadura y estructuras metálicas'),
    (15, true, 'vidrieria', 'ventana', 'Vidriería y aluminio'),
    (16, true, 'cerrajeria', 'llave', 'Cerrajería y seguridad'),
    (17, true, 'jardineria', 'arbol', 'Jardinería y paisajismo'),
    (18, true, 'fumigacion', 'bicho', 'Fumigación y control de plagas'),
    (19, true, 'limpieza', 'escoba', 'Limpieza'),
    (20, true, 'mecanica', 'auto', 'Mecánica automotriz'),
    (21, true, 'carroceria', 'pintura-auto', 'Carrocería y pintura automotriz'),
    (22, true, 'peluqueria', 'tijera', 'Peluquería y barbería'),
    (23, true, 'estetica', 'estrella', 'Estética y cuidado personal'),
    (24, true, 'masajes', 'mano', 'Masajes y terapias corporales'),
    (25, true, 'salud', 'corazon', 'Salud a domicilio'),
    (26, true, 'cuidado-personas', 'persona', 'Cuidado de personas'),
    (27, true, 'educacion', 'libro', 'Clases particulares y reforzamiento'),
    (28, true, 'idiomas', 'globo', 'Idiomas'),
    (29, true, 'musica', 'nota', 'Música'),
    (30, true, 'informatica', 'monitor', 'Informática y tecnología'),
    (31, true, 'seguridad-electronica', 'camara', 'Seguridad electrónica'),
    (32, true, 'fotografia', 'camara-foto', 'Fotografía y video'),
    (33, true, 'eventos', 'fiesta', 'Eventos y espectáculos'),
    (34, true, 'flete', 'camion', 'Flete y mudanzas'),
    (35, true, 'mascotas', 'huella', 'Mascotas'),
    (36, true, 'diseno', 'lapiz', 'Diseño y comunicación'),
    (37, true, 'costura', 'aguja', 'Costura y textil'),
    (38, true, 'alimentacion', 'chef', 'Alimentación y cocina'),
    (39, true, 'deporte', 'pesa', 'Deportes y entrenamiento'),
    (40, true, 'piscinas', 'agua', 'Piscinas'),
    (41, true, 'topografia', 'mapa', 'Topografía y agrimensura')
ON CONFLICT DO NOTHING;
";

        /// <summary>
        /// Servicios 601-4104. Las claves (nombre_normalizado) son las de Texto.ClaveDeNombre:
        /// NFD, sin marcas, NFC, espacios comprimidos, Trim y minusculas.
        /// </summary>
        internal const string SqlServicios = @"
INSERT INTO servicios (id, descripcion, es_catalogo, nombre, nombre_normalizado, rubro_id) VALUES
    (601, NULL, true, 'Instalación eléctrica domiciliaria', 'instalacion electrica domiciliaria', 6),
    (602, NULL, true, 'Tableros eléctricos', 'tableros electricos', 6),
    (603, NULL, true, 'Iluminación interior y exterior', 'iluminacion interior y exterior', 6),
    (604, NULL, true, 'Instalación de citófonos', 'instalacion de citofonos', 6),
    (605, NULL, true, 'Canalización eléctrica', 'canalizacion electrica', 6),
    (606, NULL, true, 'Certificación SEC', 'certificacion sec', 6),
    (607, NULL, true, 'Mantención eléctrica', 'mantencion electrica', 6),
    (608, NULL, true, 'Instalación de enchufes e interruptores', 'instalacion de enchufes e interruptores', 6),
    (609, NULL, true, 'Reparación de cortocircuitos', 'reparacion de cortocircuitos', 6),
    (610, NULL, true, 'Instalación de luminarias LED', 'instalacion de luminarias led', 6),
    (701, NULL, true, 'Reparación de cañerías', 'reparacion de canerias', 7),
    (702, NULL, true, 'Destape de cañerías y desagües', 'destape de canerias y desagues', 7),
    (703, NULL, true, 'Instalación de artefactos sanitarios', 'instalacion de artefactos sanitarios', 7),
    (704, NULL, true, 'Instalación de calefón o caldera', 'instalacion de calefon o caldera', 7),
    (705, NULL, true, 'Instalación de termos eléctricos', 'instalacion de termos electricos', 7),
    (706, NULL, true, 'Reparación de filtraciones', 'reparacion de filtraciones', 7),
    (707, NULL, true, 'Red de agua caliente y fría', 'red de agua caliente y fria', 7),
    (708, NULL, true, 'Instalación de llaves y griferías', 'instalacion de llaves y griferias', 7),
    (709, NULL, true, 'Mantención de estanques y bombas', 'mantencion de estanques y bombas', 7),
    (801, NULL, true, 'Pintura de interiores', 'pintura de interiores', 8),
    (802, NULL, true, 'Pintura de exteriores y fachadas', 'pintura de exteriores y fachadas', 8),
    (803, NULL, true, 'Barniz y lacado de maderas', 'barniz y lacado de maderas', 8),
    (804, NULL, true, 'Empaste y estuco', 'empaste y estuco', 8),
    (805, NULL, true, 'Papel mural', 'papel mural', 8),
    (806, NULL, true, 'Revestimiento de muros', 'revestimiento de muros', 8),
    (807, NULL, true, 'Pintura decorativa y texturas', 'pintura decorativa y texturas', 8),
    (808, NULL, true, 'Impermeabilización de muros', 'impermeabilizacion de muros', 8),
    (901, NULL, true, 'Muebles a medida', 'muebles a medida', 9),
    (902, NULL, true, 'Closets y vestidores', 'closets y vestidores', 9),
    (903, NULL, true, 'Muebles de cocina', 'muebles de cocina', 9),
    (904, NULL, true, 'Puertas y marcos', 'puertas y marcos', 9),
    (905, NULL, true, 'Reparación de muebles', 'reparacion de muebles', 9),
    (906, NULL, true, 'Pisos de madera y deck', 'pisos de madera y deck', 9),
    (907, NULL, true, 'Pergolas y cobertizos', 'pergolas y cobertizos', 9),
    (908, NULL, true, 'Estanterías y repisas', 'estanterias y repisas', 9),
    (1001, NULL, true, 'Radieres y losas', 'radieres y losas', 10),
    (1002, NULL, true, 'Estuco y enlucido', 'estuco y enlucido', 10),
    (1003, NULL, true, 'Levantamiento de muros', 'levantamiento de muros', 10),
    (1004, NULL, true, 'Ampliaciones menores', 'ampliaciones menores', 10),
    (1005, NULL, true, 'Reparación de muros y grietas', 'reparacion de muros y grietas', 10),
    (1006, NULL, true, 'Demolición menor', 'demolicion menor', 10),
    (1007, NULL, true, 'Construcción de cierros perimetrales', 'construccion de cierros perimetrales', 10),
    (1101, NULL, true, 'Reparación de techos', 'reparacion de techos', 11),
    (1102, NULL, true, 'Instalación de canaletas', 'instalacion de canaletas', 11),
    (1103, NULL, true, 'Bajadas de agua', 'bajadas de agua', 11),
    (1104, NULL, true, 'Impermeabilización de techos', 'impermeabilizacion de techos', 11),
    (1105, NULL, true, 'Instalación de tejados y planchas', 'instalacion de tejados y planchas', 11),
    (1106, NULL, true, 'Limpieza de canaletas', 'limpieza de canaletas', 11),
    (1107, NULL, true, 'Instalación de tragaluces', 'instalacion de tragaluces', 11),
    (1201, NULL, true, 'Instalación de cerámica y porcelanato', 'instalacion de ceramica y porcelanato', 12),
    (1202, NULL, true, 'Piso flotante y vinílico', 'piso flotante y vinilico', 12),
    (1203, NULL, true, 'Baldosas y palmetas', 'baldosas y palmetas', 12),
    (1204, NULL, true, 'Pulido y vitrificado de pisos', 'pulido y vitrificado de pisos', 12),
    (1205, NULL, true, 'Alfombra y cubrepiso', 'alfombra y cubrepiso', 12),
    (1206, NULL, true, 'Reparación de pisos', 'reparacion de pisos', 12),
    (1301, NULL, true, 'Instalación de aire acondicionado', 'instalacion de aire acondicionado', 13),
    (1302, NULL, true, 'Mantención de aire acondicionado', 'mantencion de aire acondicionado', 13),
    (1303, NULL, true, 'Instalación de calefacción central', 'instalacion de calefaccion central', 13),
    (1304, NULL, true, 'Mantención de estufas y calderas', 'mantencion de estufas y calderas', 13),
    (1305, NULL, true, 'Ventilación y extracción', 'ventilacion y extraccion', 13),
    (1306, NULL, true, 'Refrigeración comercial', 'refrigeracion comercial', 13),
    (1307, NULL, true, 'Instalación de losa radiante', 'instalacion de losa radiante', 13),
    (1401, NULL, true, 'Rejas y protecciones', 'rejas y protecciones', 14),
    (1402, NULL, true, 'Portones y puertas metálicas', 'portones y puertas metalicas', 14),
    (1403, NULL, true, 'Barandas y pasamanos', 'barandas y pasamanos', 14),
    (1404, NULL, true, 'Escaleras metálicas', 'escaleras metalicas', 14),
    (1405, NULL, true, 'Estructuras y galpones', 'estructuras y galpones', 14),
    (1406, NULL, true, 'Soldadura MIG, TIG y arco', 'soldadura mig, tig y arco', 14),
    (1407, NULL, true, 'Reparación de estructuras metálicas', 'reparacion de estructuras metalicas', 14),
    (1501, NULL, true, 'Ventanas de aluminio y PVC', 'ventanas de aluminio y pvc', 15),
    (1502, NULL, true, 'Mamparas de baño', 'mamparas de bano', 15),
    (1503, NULL, true, 'Espejos a medida', 'espejos a medida', 15),
    (1504, NULL, true, 'Termopaneles y DVH', 'termopaneles y dvh', 15),
    (1505, NULL, true, 'Cierres de terraza', 'cierres de terraza', 15),
    (1506, NULL, true, 'Cambio de cristales', 'cambio de cristales', 15),
    (1507, NULL, true, 'Puertas de vidrio', 'puertas de vidrio', 15),
    (1601, NULL, true, 'Apertura de puertas', 'apertura de puertas', 16),
    (1602, NULL, true, 'Cambio de chapas y cerraduras', 'cambio de chapas y cerraduras', 16),
    (1603, NULL, true, 'Cerraduras de seguridad', 'cerraduras de seguridad', 16),
    (1604, NULL, true, 'Llaves codificadas y de auto', 'llaves codificadas y de auto', 16),
    (1605, NULL, true, 'Cajas fuertes', 'cajas fuertes', 16),
    (1606, NULL, true, 'Cerraduras digitales', 'cerraduras digitales', 16),
    (1701, NULL, true, 'Corte de pasto', 'corte de pasto', 17),
    (1702, NULL, true, 'Poda de árboles y arbustos', 'poda de arboles y arbustos', 17),
    (1703, NULL, true, 'Diseño de jardines', 'diseno de jardines', 17),
    (1704, NULL, true, 'Riego automático', 'riego automatico', 17),
    (1705, NULL, true, 'Mantención de áreas verdes', 'mantencion de areas verdes', 17),
    (1706, NULL, true, 'Instalación de césped', 'instalacion de cesped', 17),
    (1707, NULL, true, 'Tala y extracción de árboles', 'tala y extraccion de arboles', 17),
    (1708, NULL, true, 'Huertos urbanos', 'huertos urbanos', 17),
    (1709, NULL, true, 'Desmalezado y limpieza de terrenos', 'desmalezado y limpieza de terrenos', 17),
    (1801, NULL, true, 'Fumigación de casas y oficinas', 'fumigacion de casas y oficinas', 18),
    (1802, NULL, true, 'Desratización', 'desratizacion', 18),
    (1803, NULL, true, 'Control de termitas', 'control de termitas', 18),
    (1804, NULL, true, 'Sanitización y desinfección', 'sanitizacion y desinfeccion', 18),
    (1805, NULL, true, 'Control de avispas y abejas', 'control de avispas y abejas', 18),
    (1806, NULL, true, 'Control de pulgas y garrapatas', 'control de pulgas y garrapatas', 18),
    (1901, NULL, true, 'Aseo de hogares', 'aseo de hogares', 19),
    (1902, NULL, true, 'Limpieza de oficinas', 'limpieza de oficinas', 19),
    (1903, NULL, true, 'Limpieza post construcción', 'limpieza post construccion', 19),
    (1904, NULL, true, 'Limpieza de vidrios en altura', 'limpieza de vidrios en altura', 19),
    (1905, NULL, true, 'Lavado de alfombras y tapices', 'lavado de alfombras y tapices', 19),
    (1906, NULL, true, 'Limpieza de cortinas', 'limpieza de cortinas', 19),
    (1907, NULL, true, 'Limpieza industrial', 'limpieza industrial', 19),
    (1908, NULL, true, 'Limpieza de fachadas', 'limpieza de fachadas', 19),
    (2001, NULL, true, 'Diagnóstico con scanner', 'diagnostico con scanner', 20),
    (2002, NULL, true, 'Frenos y discos', 'frenos y discos', 20),
    (2003, NULL, true, 'Suspensión y amortiguadores', 'suspension y amortiguadores', 20),
    (2004, NULL, true, 'Reparación de motor', 'reparacion de motor', 20),
    (2005, NULL, true, 'Cambio de aceite y filtros', 'cambio de aceite y filtros', 20),
    (2006, NULL, true, 'Afinamiento', 'afinamiento', 20),
    (2007, NULL, true, 'Transmisión y embrague', 'transmision y embrague', 20),
    (2008, NULL, true, 'Neumáticos y alineación', 'neumaticos y alineacion', 20),
    (2009, NULL, true, 'Mecánico a domicilio', 'mecanico a domicilio', 20),
    (2101, NULL, true, 'Desabolladura y pintura', 'desabolladura y pintura', 21),
    (2102, NULL, true, 'Pulido y encerrado', 'pulido y encerrado', 21),
    (2103, NULL, true, 'Tratamiento cerámico', 'tratamiento ceramico', 21),
    (2104, NULL, true, 'Polarizado de vidrios', 'polarizado de vidrios', 21),
    (2105, NULL, true, 'Reparación de parachoques', 'reparacion de parachoques', 21),
    (2106, NULL, true, 'Detailing automotriz', 'detailing automotriz', 21),
    (2201, NULL, true, 'Corte de pelo', 'corte de pelo', 22),
    (2202, NULL, true, 'Tintura y color', 'tintura y color', 22),
    (2203, NULL, true, 'Alisado y keratina', 'alisado y keratina', 22),
    (2204, NULL, true, 'Peinados y recogidos', 'peinados y recogidos', 22),
    (2205, NULL, true, 'Barbería', 'barberia', 22),
    (2206, NULL, true, 'Trenzas y extensiones', 'trenzas y extensiones', 22),
    (2207, NULL, true, 'Tratamientos capilares', 'tratamientos capilares', 22),
    (2208, NULL, true, 'Peluquería a domicilio', 'peluqueria a domicilio', 22),
    (2301, NULL, true, 'Manicure y pedicure', 'manicure y pedicure', 23),
    (2302, NULL, true, 'Uñas acrílicas y gel', 'unas acrilicas y gel', 23),
    (2303, NULL, true, 'Maquillaje profesional', 'maquillaje profesional', 23),
    (2304, NULL, true, 'Depilación', 'depilacion', 23),
    (2305, NULL, true, 'Pestañas y cejas', 'pestanas y cejas', 23),
    (2306, NULL, true, 'Limpieza facial', 'limpieza facial', 23),
    (2307, NULL, true, 'Podología', 'podologia', 23),
    (2401, NULL, true, 'Masaje descontracturante', 'masaje descontracturante', 24),
    (2402, NULL, true, 'Masaje de relajación', 'masaje de relajacion', 24),
    (2403, NULL, true, 'Drenaje linfático', 'drenaje linfatico', 24),
    (2404, NULL, true, 'Reflexología', 'reflexologia', 24),
    (2405, NULL, true, 'Masaje con piedras calientes', 'masaje con piedras calientes', 24),
    (2406, NULL, true, 'Quiropraxia', 'quiropraxia', 24),
    (2407, NULL, true, 'Reiki y terapias energéticas', 'reiki y terapias energeticas', 24),
    (2501, NULL, true, 'Enfermería a domicilio', 'enfermeria a domicilio', 25),
    (2502, NULL, true, 'Kinesiología', 'kinesiologia', 25),
    (2503, NULL, true, 'Fonoaudiología', 'fonoaudiologia', 25),
    (2504, NULL, true, 'Terapia ocupacional', 'terapia ocupacional', 25),
    (2505, NULL, true, 'Nutrición y dietética', 'nutricion y dietetica', 25),
    (2506, NULL, true, 'Psicología', 'psicologia', 25),
    (2507, NULL, true, 'Curaciones y retiro de puntos', 'curaciones y retiro de puntos', 25),
    (2508, NULL, true, 'Toma de muestras a domicilio', 'toma de muestras a domicilio', 25),
    (2509, NULL, true, 'Control de signos vitales', 'control de signos vitales', 25),
    (2601, NULL, true, 'Cuidado de adultos mayores', 'cuidado de adultos mayores', 26),
    (2602, NULL, true, 'Acompañamiento hospitalario', 'acompanamiento hospitalario', 26),
    (2603, NULL, true, 'Cuidado de personas con discapacidad', 'cuidado de personas con discapacidad', 26),
    (2604, NULL, true, 'Cuidado nocturno', 'cuidado nocturno', 26),
    (2605, NULL, true, 'Niñera y cuidado infantil', 'ninera y cuidado infantil', 26),
    (2701, NULL, true, 'Matemáticas', 'matematicas', 27),
    (2702, NULL, true, 'Lenguaje y comunicación', 'lenguaje y comunicacion', 27),
    (2703, NULL, true, 'Ciencias naturales', 'ciencias naturales', 27),
    (2704, NULL, true, 'Historia y ciencias sociales', 'historia y ciencias sociales', 27),
    (2705, NULL, true, 'Física', 'fisica', 27),
    (2706, NULL, true, 'Química', 'quimica', 27),
    (2707, NULL, true, 'Preparación PAES', 'preparacion paes', 27),
    (2708, NULL, true, 'Educación básica general', 'educacion basica general', 27),
    (2709, NULL, true, 'Apoyo escolar y tareas', 'apoyo escolar y tareas', 27),
    (2801, NULL, true, 'Inglés', 'ingles', 28),
    (2802, NULL, true, 'Francés', 'frances', 28),
    (2803, NULL, true, 'Alemán', 'aleman', 28),
    (2804, NULL, true, 'Portugués', 'portugues', 28),
    (2805, NULL, true, 'Chino mandarín', 'chino mandarin', 28),
    (2806, NULL, true, 'Italiano', 'italiano', 28),
    (2807, NULL, true, 'Español para extranjeros', 'espanol para extranjeros', 28),
    (2808, NULL, true, 'Mapudungun', 'mapudungun', 28),
    (2901, NULL, true, 'Clases de guitarra', 'clases de guitarra', 29),
    (2902, NULL, true, 'Clases de piano y teclado', 'clases de piano y teclado', 29),
    (2903, NULL, true, 'Clases de canto', 'clases de canto', 29),
    (2904, NULL, true, 'Clases de batería y percusión', 'clases de bateria y percusion', 29),
    (2905, NULL, true, 'Clases de violín', 'clases de violin', 29),
    (2906, NULL, true, 'Clases de bajo', 'clases de bajo', 29),
    (2907, NULL, true, 'Teoría musical y solfeo', 'teoria musical y solfeo', 29),
    (3001, NULL, true, 'Reparación de computadores', 'reparacion de computadores', 30),
    (3002, NULL, true, 'Reparación de notebooks', 'reparacion de notebooks', 30),
    (3003, NULL, true, 'Reparación de celulares y tablets', 'reparacion de celulares y tablets', 30),
    (3004, NULL, true, 'Formateo e instalación de software', 'formateo e instalacion de software', 30),
    (3005, NULL, true, 'Recuperación de datos', 'recuperacion de datos', 30),
    (3006, NULL, true, 'Soporte técnico a domicilio', 'soporte tecnico a domicilio', 30),
    (3007, NULL, true, 'Desarrollo de páginas web', 'desarrollo de paginas web', 30),
    (3008, NULL, true, 'Tiendas online y e-commerce', 'tiendas online y e-commerce', 30),
    (3009, NULL, true, 'Redes domésticas y WiFi', 'redes domesticas y wifi', 30),
    (3010, NULL, true, 'Cableado estructurado', 'cableado estructurado', 30),
    (3011, NULL, true, 'Desarrollo de aplicaciones', 'desarrollo de aplicaciones', 30),
    (3101, NULL, true, 'Instalación de cámaras de seguridad', 'instalacion de camaras de seguridad', 31),
    (3102, NULL, true, 'Configuración de CCTV remoto', 'configuracion de cctv remoto', 31),
    (3103, NULL, true, 'Alarmas para casas y negocios', 'alarmas para casas y negocios', 31),
    (3104, NULL, true, 'Control de acceso', 'control de acceso', 31),
    (3105, NULL, true, 'Cercos eléctricos', 'cercos electricos', 31),
    (3106, NULL, true, 'Mantención de sistemas de seguridad', 'mantencion de sistemas de seguridad', 31),
    (3201, NULL, true, 'Fotografía de eventos', 'fotografia de eventos', 32),
    (3202, NULL, true, 'Fotografía de retratos', 'fotografia de retratos', 32),
    (3203, NULL, true, 'Fotografía de productos', 'fotografia de productos', 32),
    (3204, NULL, true, 'Fotografía inmobiliaria', 'fotografia inmobiliaria', 32),
    (3205, NULL, true, 'Video y edición audiovisual', 'video y edicion audiovisual', 32),
    (3206, NULL, true, 'Fotografía y video con dron', 'fotografia y video con dron', 32),
    (3207, NULL, true, 'Book fotográfico', 'book fotografico', 32),
    (3208, NULL, true, 'Transmisión en vivo', 'transmision en vivo', 32),
    (3301, NULL, true, 'DJ para fiestas y eventos', 'dj para fiestas y eventos', 33),
    (3302, NULL, true, 'Música en vivo y bandas', 'musica en vivo y bandas', 33),
    (3303, NULL, true, 'Animación de eventos', 'animacion de eventos', 33),
    (3304, NULL, true, 'Decoración y ambientación', 'decoracion y ambientacion', 33),
    (3305, NULL, true, 'Arriendo de mobiliario y equipos', 'arriendo de mobiliario y equipos', 33),
    (3306, NULL, true, 'Karaoke', 'karaoke', 33),
    (3307, NULL, true, 'Mago y espectáculo infantil', 'mago y espectaculo infantil', 33),
    (3308, NULL, true, 'Sonido e iluminación para eventos', 'sonido e iluminacion para eventos', 33),
    (3401, NULL, true, 'Mudanza local', 'mudanza local', 34),
    (3402, NULL, true, 'Mudanza interurbana', 'mudanza interurbana', 34),
    (3403, NULL, true, 'Flete por hora', 'flete por hora', 34),
    (3404, NULL, true, 'Embalaje y protección', 'embalaje y proteccion', 34),
    (3405, NULL, true, 'Carga y descarga', 'carga y descarga', 34),
    (3406, NULL, true, 'Transporte de materiales', 'transporte de materiales', 34),
    (3407, NULL, true, 'Transfer y transporte de personas', 'transfer y transporte de personas', 34),
    (3408, NULL, true, 'Transporte escolar', 'transporte escolar', 34),
    (3409, NULL, true, 'Grúa para vehículos', 'grua para vehiculos', 34),
    (3501, NULL, true, 'Veterinaria a domicilio', 'veterinaria a domicilio', 35),
    (3502, NULL, true, 'Vacunación y desparasitación', 'vacunacion y desparasitacion', 35),
    (3503, NULL, true, 'Peluquería canina y felina', 'peluqueria canina y felina', 35),
    (3504, NULL, true, 'Paseo de perros', 'paseo de perros', 35),
    (3505, NULL, true, 'Pensión y guardería de mascotas', 'pension y guarderia de mascotas', 35),
    (3506, NULL, true, 'Adiestramiento canino', 'adiestramiento canino', 35),
    (3507, NULL, true, 'Esterilización', 'esterilizacion', 35),
    (3601, NULL, true, 'Diseño de logos y marca', 'diseno de logos y marca', 36),
    (3602, NULL, true, 'Diseño gráfico e impresión', 'diseno grafico e impresion', 36),
    (3603, NULL, true, 'Community management', 'community management', 36),
    (3604, NULL, true, 'Marketing digital y publicidad', 'marketing digital y publicidad', 36),
    (3605, NULL, true, 'Diseño de catálogos y brochures', 'diseno de catalogos y brochures', 36),
    (3606, NULL, true, 'Diseño de packaging', 'diseno de packaging', 36),
    (3701, NULL, true, 'Arreglos de ropa', 'arreglos de ropa', 37),
    (3702, NULL, true, 'Confección a medida', 'confeccion a medida', 37),
    (3703, NULL, true, 'Cortinas y persianas', 'cortinas y persianas', 37),
    (3704, NULL, true, 'Tapicería de muebles', 'tapiceria de muebles', 37),
    (3705, NULL, true, 'Bordado y estampado', 'bordado y estampado', 37),
    (3801, NULL, true, 'Catering y banquetería', 'catering y banqueteria', 38),
    (3802, NULL, true, 'Chef a domicilio', 'chef a domicilio', 38),
    (3803, NULL, true, 'Pastelería y tortas', 'pasteleria y tortas', 38),
    (3804, NULL, true, 'Almuerzos y viandas', 'almuerzos y viandas', 38),
    (3805, NULL, true, 'Asados y parrilladas', 'asados y parrilladas', 38),
    (3806, NULL, true, 'Coffee break', 'coffee break', 38),
    (3807, NULL, true, 'Cocina saludable y vegana', 'cocina saludable y vegana', 38),
    (3901, NULL, true, 'Personal trainer', 'personal trainer', 39),
    (3902, NULL, true, 'Yoga', 'yoga', 39),
    (3903, NULL, true, 'Pilates', 'pilates', 39),
    (3904, NULL, true, 'Clases de natación', 'clases de natacion', 39),
    (3905, NULL, true, 'Artes marciales y defensa personal', 'artes marciales y defensa personal', 39),
    (3906, NULL, true, 'Crossfit y entrenamiento funcional', 'crossfit y entrenamiento funcional', 39),
    (3907, NULL, true, 'Preparación física deportiva', 'preparacion fisica deportiva', 39),
    (4001, NULL, true, 'Mantención de piscinas', 'mantencion de piscinas', 40),
    (4002, NULL, true, 'Limpieza de piscinas', 'limpieza de piscinas', 40),
    (4003, NULL, true, 'Reparación de bombas y filtros', 'reparacion de bombas y filtros', 40),
    (4004, NULL, true, 'Construcción de piscinas', 'construccion de piscinas', 40),
    (4005, NULL, true, 'Climatización de piscinas', 'climatizacion de piscinas', 40),
    (4101, NULL, true, 'Levantamiento topográfico', 'levantamiento topografico', 41),
    (4102, NULL, true, 'Subdivisión de terrenos', 'subdivision de terrenos', 41),
    (4103, NULL, true, 'Georreferenciación', 'georreferenciacion', 41),
    (4104, NULL, true, 'Estudio de suelos', 'estudio de suelos', 41)
ON CONFLICT DO NOTHING;
";

        /// <summary>
        /// <c>servicios.id</c> es GENERATED BY DEFAULT AS IDENTITY y los ids explicitos no mueven
        /// la secuencia. CatalogoSembrado la dejo en 1000, y estos ids llegan a 4104 (1001-1007,
        /// 1101-1107, ...): sin esto, el servicio propio que escribe un prestador por API-20
        /// chocaria con la clave primaria. Se lleva por encima del maximo de la tabla, y nunca
        /// hacia atras: si la secuencia ya iba mas arriba (servicios propios creados y
        /// borrados), se queda donde esta.
        /// </summary>
        internal const string SqlSecuencia = @"
SELECT setval(
    pg_get_serial_sequence('servicios', 'id'),
    GREATEST(
        (SELECT COALESCE(max(id), 0) FROM servicios),
        COALESCE(pg_sequence_last_value(pg_get_serial_sequence('servicios', 'id')::regclass), 0),
        1));
";

        /// <summary>
        /// Borra SOLO lo que sembro esta migracion y nadie usa. Un servicio con ofertas
        /// (prestador_servicios, con bloques y citas colgando por cascada) se queda; tambien uno
        /// propio de un prestador que hubiera caido en uno de estos ids (es_catalogo = false). Un
        /// rubro se queda si le quedan servicios (la FK servicios -> rubros es en cascada y se
        /// llevaria los servicios propios), si un perfil de prestador lo tiene, o si un buscador
        /// lo marco como rubro de interes (rubros_interes es un arreglo, sin FK).
        /// </summary>
        internal const string SqlDown = @"
DELETE FROM servicios s
WHERE s.es_catalogo
  AND s.id IN (
        601, 602, 603, 604, 605, 606, 607, 608, 609, 610, 701, 702,
        703, 704, 705, 706, 707, 708, 709, 801, 802, 803, 804, 805,
        806, 807, 808, 901, 902, 903, 904, 905, 906, 907, 908, 1001,
        1002, 1003, 1004, 1005, 1006, 1007, 1101, 1102, 1103, 1104, 1105, 1106,
        1107, 1201, 1202, 1203, 1204, 1205, 1206, 1301, 1302, 1303, 1304, 1305,
        1306, 1307, 1401, 1402, 1403, 1404, 1405, 1406, 1407, 1501, 1502, 1503,
        1504, 1505, 1506, 1507, 1601, 1602, 1603, 1604, 1605, 1606, 1701, 1702,
        1703, 1704, 1705, 1706, 1707, 1708, 1709, 1801, 1802, 1803, 1804, 1805,
        1806, 1901, 1902, 1903, 1904, 1905, 1906, 1907, 1908, 2001, 2002, 2003,
        2004, 2005, 2006, 2007, 2008, 2009, 2101, 2102, 2103, 2104, 2105, 2106,
        2201, 2202, 2203, 2204, 2205, 2206, 2207, 2208, 2301, 2302, 2303, 2304,
        2305, 2306, 2307, 2401, 2402, 2403, 2404, 2405, 2406, 2407, 2501, 2502,
        2503, 2504, 2505, 2506, 2507, 2508, 2509, 2601, 2602, 2603, 2604, 2605,
        2701, 2702, 2703, 2704, 2705, 2706, 2707, 2708, 2709, 2801, 2802, 2803,
        2804, 2805, 2806, 2807, 2808, 2901, 2902, 2903, 2904, 2905, 2906, 2907,
        3001, 3002, 3003, 3004, 3005, 3006, 3007, 3008, 3009, 3010, 3011, 3101,
        3102, 3103, 3104, 3105, 3106, 3201, 3202, 3203, 3204, 3205, 3206, 3207,
        3208, 3301, 3302, 3303, 3304, 3305, 3306, 3307, 3308, 3401, 3402, 3403,
        3404, 3405, 3406, 3407, 3408, 3409, 3501, 3502, 3503, 3504, 3505, 3506,
        3507, 3601, 3602, 3603, 3604, 3605, 3606, 3701, 3702, 3703, 3704, 3705,
        3801, 3802, 3803, 3804, 3805, 3806, 3807, 3901, 3902, 3903, 3904, 3905,
        3906, 3907, 4001, 4002, 4003, 4004, 4005, 4101, 4102, 4103, 4104)
  AND NOT EXISTS (SELECT 1 FROM prestador_servicios ps WHERE ps.servicio_id = s.id);

DELETE FROM rubros r
WHERE r.id BETWEEN 6 AND 41
  AND NOT EXISTS (SELECT 1 FROM servicios s WHERE s.rubro_id = r.id)
  AND NOT EXISTS (SELECT 1 FROM perfiles_prestador p WHERE p.rubro_id = r.id)
  AND NOT EXISTS (SELECT 1 FROM perfiles_buscador b WHERE r.id = ANY (b.rubros_interes));
";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlRubros);
            migrationBuilder.Sql(SqlServicios);
            migrationBuilder.Sql(SqlSecuencia);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // La secuencia no se devuelve: bajarla podria repetir ids de servicios propios.
            migrationBuilder.Sql(SqlDown);
        }
    }
}
