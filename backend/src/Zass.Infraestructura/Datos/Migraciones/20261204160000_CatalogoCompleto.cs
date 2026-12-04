using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814

namespace Zass.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// Expande el catalogo de 5 rubros y ~40 servicios a ~30 rubros y ~350 servicios.
    /// Cubre oficios, profesiones y servicios tecnicos de Chile.
    /// Los rubros y servicios existentes (1-5, 101-510) NO se tocan.
    /// </summary>
    public partial class CatalogoCompleto : Migration
    {
        protected override void Up(MigrationBuilder m)
        {
            // ═══════════════════════════════════════════════════════════════
            //  RUBROS NUEVOS (6-30)
            // ═══════════════════════════════════════════════════════════════

            m.InsertData(table: "rubros", columns: new[] { "id", "activo", "codigo", "icono", "nombre" }, values: new object[,]
            {
                { (short)6,  true, "electricidad",       "rayo",          "Electricidad" },
                { (short)7,  true, "gasfiteria",         "gota",          "Gasfitería" },
                { (short)8,  true, "pintura",            "brocha",        "Pintura y revestimientos" },
                { (short)9,  true, "carpinteria",        "sierra",        "Carpintería y muebles" },
                { (short)10, true, "albanileria",        "ladrillo",      "Albañilería y obra menor" },
                { (short)11, true, "techumbre",          "casa",          "Techumbre e impermeabilización" },
                { (short)12, true, "pisos",              "cuadricula",    "Pisos y revestimientos" },
                { (short)13, true, "climatizacion",      "temperatura",   "Climatización y refrigeración" },
                { (short)14, true, "soldadura",          "fuego",         "Soldadura y estructuras metálicas" },
                { (short)15, true, "vidrieria",          "ventana",       "Vidriería y aluminio" },
                { (short)16, true, "cerrajeria",         "llave",         "Cerrajería y seguridad" },
                { (short)17, true, "jardineria",         "arbol",         "Jardinería y paisajismo" },
                { (short)18, true, "fumigacion",         "bicho",         "Fumigación y control de plagas" },
                { (short)19, true, "limpieza",           "escoba",        "Limpieza" },
                { (short)20, true, "mecanica",           "auto",          "Mecánica automotriz" },
                { (short)21, true, "carroceria",         "pintura-auto",  "Carrocería y pintura automotriz" },
                { (short)22, true, "peluqueria",         "tijera",        "Peluquería y barbería" },
                { (short)23, true, "estetica",           "estrella",      "Estética y cuidado personal" },
                { (short)24, true, "masajes",            "mano",          "Masajes y terapias corporales" },
                { (short)25, true, "salud",              "corazon",       "Salud a domicilio" },
                { (short)26, true, "cuidado-personas",   "persona",       "Cuidado de personas" },
                { (short)27, true, "educacion",          "libro",         "Clases particulares y reforzamiento" },
                { (short)28, true, "idiomas",            "globo",         "Idiomas" },
                { (short)29, true, "musica",             "nota",          "Música" },
                { (short)30, true, "informatica",        "monitor",       "Informática y tecnología" },
                { (short)31, true, "seguridad-electronica", "camara",     "Seguridad electrónica" },
                { (short)32, true, "fotografia",         "camara-foto",   "Fotografía y video" },
                { (short)33, true, "eventos",            "fiesta",        "Eventos y espectáculos" },
                { (short)34, true, "flete",              "camion",        "Flete y mudanzas" },
                { (short)35, true, "mascotas",           "huella",        "Mascotas" },
                { (short)36, true, "diseno",             "lapiz",         "Diseño y comunicación" },
                { (short)37, true, "costura",            "aguja",         "Costura y textil" },
                { (short)38, true, "alimentacion",       "chef",          "Alimentación y cocina" },
                { (short)39, true, "deporte",            "pesa",          "Deportes y entrenamiento" },
                { (short)40, true, "piscinas",           "agua",          "Piscinas" },
                { (short)41, true, "topografia",         "mapa",          "Topografía y agrimensura" },
            });

            // ═══════════════════════════════════════════════════════════════
            //  SERVICIOS NUEVOS
            //  IDs desde 601 para no chocar con los existentes (101-510).
            //  nombre_normalizado: sin tildes, minúsculas.
            // ═══════════════════════════════════════════════════════════════

            m.InsertData(table: "servicios",
                columns: new[] { "id", "descripcion", "es_catalogo", "nombre", "nombre_normalizado", "rubro_id" },
                values: new object[,]
            {
                // ── Electricidad (6) ──────────────────────────────────────
                { 601, null, true, "Instalación eléctrica domiciliaria",   "instalacion electrica domiciliaria",   (short)6 },
                { 602, null, true, "Tableros eléctricos",                  "tableros electricos",                  (short)6 },
                { 603, null, true, "Iluminación interior y exterior",      "iluminacion interior y exterior",      (short)6 },
                { 604, null, true, "Instalación de citófonos",             "instalacion de citofonos",             (short)6 },
                { 605, null, true, "Canalización eléctrica",               "canalizacion electrica",               (short)6 },
                { 606, null, true, "Certificación SEC",                    "certificacion sec",                    (short)6 },
                { 607, null, true, "Mantención eléctrica",                 "mantencion electrica",                 (short)6 },
                { 608, null, true, "Instalación de enchufes e interruptores", "instalacion de enchufes e interruptores", (short)6 },
                { 609, null, true, "Reparación de cortocircuitos",         "reparacion de cortocircuitos",         (short)6 },
                { 610, null, true, "Instalación de luminarias LED",        "instalacion de luminarias led",        (short)6 },

                // ── Gasfitería (7) ────────────────────────────────────────
                { 701, null, true, "Reparación de cañerías",               "reparacion de canerias",               (short)7 },
                { 702, null, true, "Destape de cañerías y desagües",       "destape de canerias y desagues",       (short)7 },
                { 703, null, true, "Instalación de artefactos sanitarios", "instalacion de artefactos sanitarios", (short)7 },
                { 704, null, true, "Instalación de calefón o caldera",     "instalacion de calefon o caldera",     (short)7 },
                { 705, null, true, "Instalación de termos eléctricos",     "instalacion de termos electricos",     (short)7 },
                { 706, null, true, "Reparación de filtraciones",           "reparacion de filtraciones",           (short)7 },
                { 707, null, true, "Red de agua caliente y fría",          "red de agua caliente y fria",          (short)7 },
                { 708, null, true, "Instalación de llaves y griferías",    "instalacion de llaves y griferias",    (short)7 },
                { 709, null, true, "Mantención de estanques y bombas",     "mantencion de estanques y bombas",     (short)7 },

                // ── Pintura y revestimientos (8) ──────────────────────────
                { 801, null, true, "Pintura de interiores",                "pintura de interiores",                (short)8 },
                { 802, null, true, "Pintura de exteriores y fachadas",     "pintura de exteriores y fachadas",     (short)8 },
                { 803, null, true, "Barniz y lacado de maderas",           "barniz y lacado de maderas",           (short)8 },
                { 804, null, true, "Empaste y estuco",                     "empaste y estuco",                     (short)8 },
                { 805, null, true, "Papel mural",                          "papel mural",                          (short)8 },
                { 806, null, true, "Revestimiento de muros",               "revestimiento de muros",               (short)8 },
                { 807, null, true, "Pintura decorativa y texturas",        "pintura decorativa y texturas",        (short)8 },
                { 808, null, true, "Impermeabilización de muros",          "impermeabilizacion de muros",          (short)8 },

                // ── Carpintería y muebles (9) ────────────────────────────
                { 901, null, true, "Muebles a medida",                     "muebles a medida",                     (short)9 },
                { 902, null, true, "Closets y vestidores",                 "closets y vestidores",                 (short)9 },
                { 903, null, true, "Muebles de cocina",                    "muebles de cocina",                    (short)9 },
                { 904, null, true, "Puertas y marcos",                     "puertas y marcos",                     (short)9 },
                { 905, null, true, "Reparación de muebles",                "reparacion de muebles",                (short)9 },
                { 906, null, true, "Pisos de madera y deck",               "pisos de madera y deck",               (short)9 },
                { 907, null, true, "Pergolas y cobertizos",                "pergolas y cobertizos",                (short)9 },
                { 908, null, true, "Estanterías y repisas",                "estanterias y repisas",                (short)9 },

                // ── Albañilería y obra menor (10) ────────────────────────
                { 1001, null, true, "Radieres y losas",                    "radieres y losas",                     (short)10 },
                { 1002, null, true, "Estuco y enlucido",                   "estuco y enlucido",                    (short)10 },
                { 1003, null, true, "Levantamiento de muros",              "levantamiento de muros",               (short)10 },
                { 1004, null, true, "Ampliaciones menores",                "ampliaciones menores",                 (short)10 },
                { 1005, null, true, "Reparación de muros y grietas",       "reparacion de muros y grietas",        (short)10 },
                { 1006, null, true, "Demolición menor",                    "demolicion menor",                     (short)10 },
                { 1007, null, true, "Construcción de cierros perimetrales","construccion de cierros perimetrales", (short)10 },

                // ── Techumbre e impermeabilización (11) ──────────────────
                { 1101, null, true, "Reparación de techos",                "reparacion de techos",                 (short)11 },
                { 1102, null, true, "Instalación de canaletas",            "instalacion de canaletas",             (short)11 },
                { 1103, null, true, "Bajadas de agua",                     "bajadas de agua",                      (short)11 },
                { 1104, null, true, "Impermeabilización de techos",        "impermeabilizacion de techos",         (short)11 },
                { 1105, null, true, "Instalación de tejados y planchas",   "instalacion de tejados y planchas",    (short)11 },
                { 1106, null, true, "Limpieza de canaletas",               "limpieza de canaletas",                (short)11 },
                { 1107, null, true, "Instalación de tragaluces",           "instalacion de tragaluces",            (short)11 },

                // ── Pisos y revestimientos (12) ──────────────────────────
                { 1201, null, true, "Instalación de cerámica y porcelanato","instalacion de ceramica y porcelanato",(short)12 },
                { 1202, null, true, "Piso flotante y vinílico",            "piso flotante y vinilico",             (short)12 },
                { 1203, null, true, "Baldosas y palmetas",                 "baldosas y palmetas",                  (short)12 },
                { 1204, null, true, "Pulido y vitrificado de pisos",       "pulido y vitrificado de pisos",        (short)12 },
                { 1205, null, true, "Alfombra y cubrepiso",                "alfombra y cubrepiso",                 (short)12 },
                { 1206, null, true, "Reparación de pisos",                 "reparacion de pisos",                  (short)12 },

                // ── Climatización y refrigeración (13) ──────────────────
                { 1301, null, true, "Instalación de aire acondicionado",   "instalacion de aire acondicionado",    (short)13 },
                { 1302, null, true, "Mantención de aire acondicionado",    "mantencion de aire acondicionado",     (short)13 },
                { 1303, null, true, "Instalación de calefacción central",  "instalacion de calefaccion central",   (short)13 },
                { 1304, null, true, "Mantención de estufas y calderas",    "mantencion de estufas y calderas",     (short)13 },
                { 1305, null, true, "Ventilación y extracción",            "ventilacion y extraccion",             (short)13 },
                { 1306, null, true, "Refrigeración comercial",             "refrigeracion comercial",              (short)13 },
                { 1307, null, true, "Instalación de losa radiante",        "instalacion de losa radiante",         (short)13 },

                // ── Soldadura y estructuras metálicas (14) ──────────────
                { 1401, null, true, "Rejas y protecciones",                "rejas y protecciones",                 (short)14 },
                { 1402, null, true, "Portones y puertas metálicas",        "portones y puertas metalicas",         (short)14 },
                { 1403, null, true, "Barandas y pasamanos",                "barandas y pasamanos",                 (short)14 },
                { 1404, null, true, "Escaleras metálicas",                 "escaleras metalicas",                  (short)14 },
                { 1405, null, true, "Estructuras y galpones",              "estructuras y galpones",               (short)14 },
                { 1406, null, true, "Soldadura MIG, TIG y arco",          "soldadura mig tig y arco",             (short)14 },
                { 1407, null, true, "Reparación de estructuras metálicas", "reparacion de estructuras metalicas",  (short)14 },

                // ── Vidriería y aluminio (15) ────────────────────────────
                { 1501, null, true, "Ventanas de aluminio y PVC",          "ventanas de aluminio y pvc",           (short)15 },
                { 1502, null, true, "Mamparas de baño",                    "mamparas de bano",                     (short)15 },
                { 1503, null, true, "Espejos a medida",                    "espejos a medida",                     (short)15 },
                { 1504, null, true, "Termopaneles y DVH",                  "termopaneles y dvh",                   (short)15 },
                { 1505, null, true, "Cierres de terraza",                  "cierres de terraza",                   (short)15 },
                { 1506, null, true, "Cambio de cristales",                 "cambio de cristales",                  (short)15 },
                { 1507, null, true, "Puertas de vidrio",                   "puertas de vidrio",                    (short)15 },

                // ── Cerrajería y seguridad (16) ─────────────────────────
                { 1601, null, true, "Apertura de puertas",                 "apertura de puertas",                  (short)16 },
                { 1602, null, true, "Cambio de chapas y cerraduras",       "cambio de chapas y cerraduras",        (short)16 },
                { 1603, null, true, "Cerraduras de seguridad",             "cerraduras de seguridad",              (short)16 },
                { 1604, null, true, "Llaves codificadas y de auto",        "llaves codificadas y de auto",         (short)16 },
                { 1605, null, true, "Cajas fuertes",                       "cajas fuertes",                        (short)16 },
                { 1606, null, true, "Cerraduras digitales",                "cerraduras digitales",                 (short)16 },

                // ── Jardinería y paisajismo (17) ────────────────────────
                { 1701, null, true, "Corte de pasto",                      "corte de pasto",                       (short)17 },
                { 1702, null, true, "Poda de árboles y arbustos",          "poda de arboles y arbustos",           (short)17 },
                { 1703, null, true, "Diseño de jardines",                  "diseno de jardines",                   (short)17 },
                { 1704, null, true, "Riego automático",                    "riego automatico",                     (short)17 },
                { 1705, null, true, "Mantención de áreas verdes",          "mantencion de areas verdes",           (short)17 },
                { 1706, null, true, "Instalación de césped",               "instalacion de cesped",                (short)17 },
                { 1707, null, true, "Tala y extracción de árboles",        "tala y extraccion de arboles",         (short)17 },
                { 1708, null, true, "Huertos urbanos",                     "huertos urbanos",                      (short)17 },
                { 1709, null, true, "Desmalezado y limpieza de terrenos",  "desmalezado y limpieza de terrenos",   (short)17 },

                // ── Fumigación y control de plagas (18) ─────────────────
                { 1801, null, true, "Fumigación de casas y oficinas",      "fumigacion de casas y oficinas",       (short)18 },
                { 1802, null, true, "Desratización",                       "desratizacion",                        (short)18 },
                { 1803, null, true, "Control de termitas",                 "control de termitas",                  (short)18 },
                { 1804, null, true, "Sanitización y desinfección",         "sanitizacion y desinfeccion",          (short)18 },
                { 1805, null, true, "Control de avispas y abejas",         "control de avispas y abejas",          (short)18 },
                { 1806, null, true, "Control de pulgas y garrapatas",      "control de pulgas y garrapatas",       (short)18 },

                // ── Limpieza (19) ───────────────────────────────────────
                { 1901, null, true, "Aseo de hogares",                     "aseo de hogares",                      (short)19 },
                { 1902, null, true, "Limpieza de oficinas",                "limpieza de oficinas",                 (short)19 },
                { 1903, null, true, "Limpieza post construcción",          "limpieza post construccion",           (short)19 },
                { 1904, null, true, "Limpieza de vidrios en altura",       "limpieza de vidrios en altura",        (short)19 },
                { 1905, null, true, "Lavado de alfombras y tapices",       "lavado de alfombras y tapices",        (short)19 },
                { 1906, null, true, "Limpieza de cortinas",                "limpieza de cortinas",                 (short)19 },
                { 1907, null, true, "Limpieza industrial",                 "limpieza industrial",                  (short)19 },
                { 1908, null, true, "Limpieza de fachadas",                "limpieza de fachadas",                 (short)19 },

                // ── Mecánica automotriz (20) ────────────────────────────
                { 2001, null, true, "Diagnóstico con scanner",             "diagnostico con scanner",              (short)20 },
                { 2002, null, true, "Frenos y discos",                     "frenos y discos",                      (short)20 },
                { 2003, null, true, "Suspensión y amortiguadores",         "suspension y amortiguadores",          (short)20 },
                { 2004, null, true, "Reparación de motor",                 "reparacion de motor",                  (short)20 },
                { 2005, null, true, "Cambio de aceite y filtros",          "cambio de aceite y filtros",           (short)20 },
                { 2006, null, true, "Afinamiento",                         "afinamiento",                          (short)20 },
                { 2007, null, true, "Transmisión y embrague",              "transmision y embrague",               (short)20 },
                { 2008, null, true, "Neumáticos y alineación",             "neumaticos y alineacion",              (short)20 },
                { 2009, null, true, "Mecánico a domicilio",                "mecanico a domicilio",                 (short)20 },

                // ── Carrocería y pintura automotriz (21) ────────────────
                { 2101, null, true, "Desabolladura y pintura",             "desabolladura y pintura",              (short)21 },
                { 2102, null, true, "Pulido y encerrado",                  "pulido y encerrado",                   (short)21 },
                { 2103, null, true, "Tratamiento cerámico",                "tratamiento ceramico",                 (short)21 },
                { 2104, null, true, "Polarizado de vidrios",               "polarizado de vidrios",                (short)21 },
                { 2105, null, true, "Reparación de parachoques",           "reparacion de parachoques",            (short)21 },
                { 2106, null, true, "Detailing automotriz",                "detailing automotriz",                 (short)21 },

                // ── Peluquería y barbería (22) ──────────────────────────
                { 2201, null, true, "Corte de pelo",                       "corte de pelo",                        (short)22 },
                { 2202, null, true, "Tintura y color",                     "tintura y color",                      (short)22 },
                { 2203, null, true, "Alisado y keratina",                  "alisado y keratina",                   (short)22 },
                { 2204, null, true, "Peinados y recogidos",                "peinados y recogidos",                 (short)22 },
                { 2205, null, true, "Barbería",                            "barberia",                             (short)22 },
                { 2206, null, true, "Trenzas y extensiones",               "trenzas y extensiones",                (short)22 },
                { 2207, null, true, "Tratamientos capilares",              "tratamientos capilares",               (short)22 },
                { 2208, null, true, "Peluquería a domicilio",              "peluqueria a domicilio",               (short)22 },

                // ── Estética y cuidado personal (23) ────────────────────
                { 2301, null, true, "Manicure y pedicure",                 "manicure y pedicure",                  (short)23 },
                { 2302, null, true, "Uñas acrílicas y gel",                "unas acrilicas y gel",                 (short)23 },
                { 2303, null, true, "Maquillaje profesional",              "maquillaje profesional",               (short)23 },
                { 2304, null, true, "Depilación",                          "depilacion",                           (short)23 },
                { 2305, null, true, "Pestañas y cejas",                    "pestanas y cejas",                     (short)23 },
                { 2306, null, true, "Limpieza facial",                     "limpieza facial",                      (short)23 },
                { 2307, null, true, "Podología",                           "podologia",                            (short)23 },

                // ── Masajes y terapias corporales (24) ──────────────────
                { 2401, null, true, "Masaje descontracturante",            "masaje descontracturante",             (short)24 },
                { 2402, null, true, "Masaje de relajación",                "masaje de relajacion",                 (short)24 },
                { 2403, null, true, "Drenaje linfático",                   "drenaje linfatico",                    (short)24 },
                { 2404, null, true, "Reflexología",                        "reflexologia",                         (short)24 },
                { 2405, null, true, "Masaje con piedras calientes",        "masaje con piedras calientes",         (short)24 },
                { 2406, null, true, "Quiropraxia",                         "quiropraxia",                          (short)24 },
                { 2407, null, true, "Reiki y terapias energéticas",        "reiki y terapias energeticas",         (short)24 },

                // ── Salud a domicilio (25) ──────────────────────────────
                { 2501, null, true, "Enfermería a domicilio",              "enfermeria a domicilio",               (short)25 },
                { 2502, null, true, "Kinesiología",                        "kinesiologia",                         (short)25 },
                { 2503, null, true, "Fonoaudiología",                      "fonoaudiologia",                       (short)25 },
                { 2504, null, true, "Terapia ocupacional",                 "terapia ocupacional",                  (short)25 },
                { 2505, null, true, "Nutrición y dietética",               "nutricion y dietetica",                (short)25 },
                { 2506, null, true, "Psicología",                          "psicologia",                           (short)25 },
                { 2507, null, true, "Curaciones y retiro de puntos",       "curaciones y retiro de puntos",        (short)25 },
                { 2508, null, true, "Toma de muestras a domicilio",        "toma de muestras a domicilio",         (short)25 },
                { 2509, null, true, "Control de signos vitales",           "control de signos vitales",            (short)25 },

                // ── Cuidado de personas (26) ────────────────────────────
                { 2601, null, true, "Cuidado de adultos mayores",          "cuidado de adultos mayores",           (short)26 },
                { 2602, null, true, "Acompañamiento hospitalario",         "acompanamiento hospitalario",          (short)26 },
                { 2603, null, true, "Cuidado de personas con discapacidad","cuidado de personas con discapacidad", (short)26 },
                { 2604, null, true, "Cuidado nocturno",                    "cuidado nocturno",                     (short)26 },
                { 2605, null, true, "Niñera y cuidado infantil",           "ninera y cuidado infantil",            (short)26 },

                // ── Clases particulares y reforzamiento (27) ────────────
                { 2701, null, true, "Matemáticas",                         "matematicas",                          (short)27 },
                { 2702, null, true, "Lenguaje y comunicación",             "lenguaje y comunicacion",              (short)27 },
                { 2703, null, true, "Ciencias naturales",                  "ciencias naturales",                   (short)27 },
                { 2704, null, true, "Historia y ciencias sociales",        "historia y ciencias sociales",         (short)27 },
                { 2705, null, true, "Física",                              "fisica",                               (short)27 },
                { 2706, null, true, "Química",                             "quimica",                              (short)27 },
                { 2707, null, true, "Preparación PAES",                    "preparacion paes",                     (short)27 },
                { 2708, null, true, "Educación básica general",            "educacion basica general",             (short)27 },
                { 2709, null, true, "Apoyo escolar y tareas",              "apoyo escolar y tareas",               (short)27 },

                // ── Idiomas (28) ────────────────────────────────────────
                { 2801, null, true, "Inglés",                              "ingles",                               (short)28 },
                { 2802, null, true, "Francés",                             "frances",                              (short)28 },
                { 2803, null, true, "Alemán",                              "aleman",                               (short)28 },
                { 2804, null, true, "Portugués",                           "portugues",                            (short)28 },
                { 2805, null, true, "Chino mandarín",                      "chino mandarin",                       (short)28 },
                { 2806, null, true, "Italiano",                            "italiano",                             (short)28 },
                { 2807, null, true, "Español para extranjeros",            "espanol para extranjeros",             (short)28 },
                { 2808, null, true, "Mapudungun",                          "mapudungun",                           (short)28 },

                // ── Música (29) ─────────────────────────────────────────
                { 2901, null, true, "Clases de guitarra",                  "clases de guitarra",                   (short)29 },
                { 2902, null, true, "Clases de piano y teclado",           "clases de piano y teclado",            (short)29 },
                { 2903, null, true, "Clases de canto",                     "clases de canto",                      (short)29 },
                { 2904, null, true, "Clases de batería y percusión",       "clases de bateria y percusion",        (short)29 },
                { 2905, null, true, "Clases de violín",                    "clases de violin",                     (short)29 },
                { 2906, null, true, "Clases de bajo",                      "clases de bajo",                       (short)29 },
                { 2907, null, true, "Teoría musical y solfeo",             "teoria musical y solfeo",              (short)29 },

                // ── Informática y tecnología (30) ───────────────────────
                { 3001, null, true, "Reparación de computadores",          "reparacion de computadores",           (short)30 },
                { 3002, null, true, "Reparación de notebooks",             "reparacion de notebooks",              (short)30 },
                { 3003, null, true, "Reparación de celulares y tablets",   "reparacion de celulares y tablets",    (short)30 },
                { 3004, null, true, "Formateo e instalación de software",  "formateo e instalacion de software",   (short)30 },
                { 3005, null, true, "Recuperación de datos",               "recuperacion de datos",                (short)30 },
                { 3006, null, true, "Soporte técnico a domicilio",         "soporte tecnico a domicilio",          (short)30 },
                { 3007, null, true, "Desarrollo de páginas web",           "desarrollo de paginas web",            (short)30 },
                { 3008, null, true, "Tiendas online y e-commerce",         "tiendas online y e-commerce",          (short)30 },
                { 3009, null, true, "Redes domésticas y WiFi",             "redes domesticas y wifi",              (short)30 },
                { 3010, null, true, "Cableado estructurado",               "cableado estructurado",                (short)30 },
                { 3011, null, true, "Desarrollo de aplicaciones",          "desarrollo de aplicaciones",           (short)30 },

                // ── Seguridad electrónica (31) ──────────────────────────
                { 3101, null, true, "Instalación de cámaras de seguridad","instalacion de camaras de seguridad",  (short)31 },
                { 3102, null, true, "Configuración de CCTV remoto",        "configuracion de cctv remoto",         (short)31 },
                { 3103, null, true, "Alarmas para casas y negocios",       "alarmas para casas y negocios",        (short)31 },
                { 3104, null, true, "Control de acceso",                   "control de acceso",                    (short)31 },
                { 3105, null, true, "Cercos eléctricos",                   "cercos electricos",                    (short)31 },
                { 3106, null, true, "Mantención de sistemas de seguridad", "mantencion de sistemas de seguridad",  (short)31 },

                // ── Fotografía y video (32) ─────────────────────────────
                { 3201, null, true, "Fotografía de eventos",               "fotografia de eventos",                (short)32 },
                { 3202, null, true, "Fotografía de retratos",              "fotografia de retratos",               (short)32 },
                { 3203, null, true, "Fotografía de productos",             "fotografia de productos",              (short)32 },
                { 3204, null, true, "Fotografía inmobiliaria",             "fotografia inmobiliaria",              (short)32 },
                { 3205, null, true, "Video y edición audiovisual",         "video y edicion audiovisual",          (short)32 },
                { 3206, null, true, "Fotografía y video con dron",         "fotografia y video con dron",          (short)32 },
                { 3207, null, true, "Book fotográfico",                    "book fotografico",                     (short)32 },
                { 3208, null, true, "Transmisión en vivo",                 "transmision en vivo",                  (short)32 },

                // ── Eventos y espectáculos (33) ─────────────────────────
                { 3301, null, true, "DJ para fiestas y eventos",           "dj para fiestas y eventos",            (short)33 },
                { 3302, null, true, "Música en vivo y bandas",             "musica en vivo y bandas",              (short)33 },
                { 3303, null, true, "Animación de eventos",                "animacion de eventos",                 (short)33 },
                { 3304, null, true, "Decoración y ambientación",           "decoracion y ambientacion",            (short)33 },
                { 3305, null, true, "Arriendo de mobiliario y equipos",    "arriendo de mobiliario y equipos",     (short)33 },
                { 3306, null, true, "Karaoke",                             "karaoke",                              (short)33 },
                { 3307, null, true, "Mago y espectáculo infantil",         "mago y espectaculo infantil",          (short)33 },
                { 3308, null, true, "Sonido e iluminación para eventos",   "sonido e iluminacion para eventos",    (short)33 },

                // ── Flete y mudanzas (34) ───────────────────────────────
                { 3401, null, true, "Mudanza local",                       "mudanza local",                        (short)34 },
                { 3402, null, true, "Mudanza interurbana",                 "mudanza interurbana",                  (short)34 },
                { 3403, null, true, "Flete por hora",                      "flete por hora",                       (short)34 },
                { 3404, null, true, "Embalaje y protección",               "embalaje y proteccion",                (short)34 },
                { 3405, null, true, "Carga y descarga",                    "carga y descarga",                     (short)34 },
                { 3406, null, true, "Transporte de materiales",            "transporte de materiales",             (short)34 },
                { 3407, null, true, "Transfer y transporte de personas",   "transfer y transporte de personas",    (short)34 },
                { 3408, null, true, "Transporte escolar",                  "transporte escolar",                   (short)34 },
                { 3409, null, true, "Grúa para vehículos",                 "grua para vehiculos",                  (short)34 },

                // ── Mascotas (35) ───────────────────────────────────────
                { 3501, null, true, "Veterinaria a domicilio",             "veterinaria a domicilio",              (short)35 },
                { 3502, null, true, "Vacunación y desparasitación",        "vacunacion y desparasitacion",         (short)35 },
                { 3503, null, true, "Peluquería canina y felina",          "peluqueria canina y felina",           (short)35 },
                { 3504, null, true, "Paseo de perros",                     "paseo de perros",                      (short)35 },
                { 3505, null, true, "Pensión y guardería de mascotas",     "pension y guarderia de mascotas",      (short)35 },
                { 3506, null, true, "Adiestramiento canino",               "adiestramiento canino",                (short)35 },
                { 3507, null, true, "Esterilización",                      "esterilizacion",                       (short)35 },

                // ── Diseño y comunicación (36) ──────────────────────────
                { 3601, null, true, "Diseño de logos y marca",             "diseno de logos y marca",              (short)36 },
                { 3602, null, true, "Diseño gráfico e impresión",          "diseno grafico e impresion",           (short)36 },
                { 3603, null, true, "Community management",                "community management",                 (short)36 },
                { 3604, null, true, "Marketing digital y publicidad",      "marketing digital y publicidad",       (short)36 },
                { 3605, null, true, "Diseño de catálogos y brochures",     "diseno de catalogos y brochures",      (short)36 },
                { 3606, null, true, "Diseño de packaging",                 "diseno de packaging",                  (short)36 },

                // ── Costura y textil (37) ───────────────────────────────
                { 3701, null, true, "Arreglos de ropa",                    "arreglos de ropa",                     (short)37 },
                { 3702, null, true, "Confección a medida",                 "confeccion a medida",                  (short)37 },
                { 3703, null, true, "Cortinas y persianas",                "cortinas y persianas",                 (short)37 },
                { 3704, null, true, "Tapicería de muebles",                "tapiceria de muebles",                 (short)37 },
                { 3705, null, true, "Bordado y estampado",                 "bordado y estampado",                  (short)37 },

                // ── Alimentación y cocina (38) ──────────────────────────
                { 3801, null, true, "Catering y banquetería",              "catering y banqueteria",               (short)38 },
                { 3802, null, true, "Chef a domicilio",                    "chef a domicilio",                     (short)38 },
                { 3803, null, true, "Pastelería y tortas",                 "pasteleria y tortas",                  (short)38 },
                { 3804, null, true, "Almuerzos y viandas",                 "almuerzos y viandas",                  (short)38 },
                { 3805, null, true, "Asados y parrilladas",                "asados y parrilladas",                 (short)38 },
                { 3806, null, true, "Coffee break",                        "coffee break",                         (short)38 },
                { 3807, null, true, "Cocina saludable y vegana",           "cocina saludable y vegana",            (short)38 },

                // ── Deportes y entrenamiento (39) ───────────────────────
                { 3901, null, true, "Personal trainer",                    "personal trainer",                     (short)39 },
                { 3902, null, true, "Yoga",                                "yoga",                                 (short)39 },
                { 3903, null, true, "Pilates",                             "pilates",                              (short)39 },
                { 3904, null, true, "Clases de natación",                  "clases de natacion",                   (short)39 },
                { 3905, null, true, "Artes marciales y defensa personal",  "artes marciales y defensa personal",   (short)39 },
                { 3906, null, true, "Crossfit y entrenamiento funcional",  "crossfit y entrenamiento funcional",   (short)39 },
                { 3907, null, true, "Preparación física deportiva",        "preparacion fisica deportiva",         (short)39 },

                // ── Piscinas (40) ───────────────────────────────────────
                { 4001, null, true, "Mantención de piscinas",              "mantencion de piscinas",               (short)40 },
                { 4002, null, true, "Limpieza de piscinas",                "limpieza de piscinas",                 (short)40 },
                { 4003, null, true, "Reparación de bombas y filtros",      "reparacion de bombas y filtros",       (short)40 },
                { 4004, null, true, "Construcción de piscinas",            "construccion de piscinas",             (short)40 },
                { 4005, null, true, "Climatización de piscinas",           "climatizacion de piscinas",            (short)40 },

                // ── Topografía y agrimensura (41) ───────────────────────
                { 4101, null, true, "Levantamiento topográfico",           "levantamiento topografico",            (short)41 },
                { 4102, null, true, "Subdivisión de terrenos",             "subdivision de terrenos",              (short)41 },
                { 4103, null, true, "Georreferenciación",                  "georreferenciacion",                   (short)41 },
                { 4104, null, true, "Estudio de suelos",                   "estudio de suelos",                    (short)41 },
            });
        }

        protected override void Down(MigrationBuilder m)
        {
            // Quitar servicios nuevos (601+)
            for (var id = 601; id <= 610; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 701; id <= 709; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 801; id <= 808; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 901; id <= 908; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1001; id <= 1007; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1101; id <= 1107; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1201; id <= 1206; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1301; id <= 1307; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1401; id <= 1407; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1501; id <= 1507; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1601; id <= 1606; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1701; id <= 1709; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1801; id <= 1806; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 1901; id <= 1908; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2001; id <= 2009; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2101; id <= 2106; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2201; id <= 2208; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2301; id <= 2307; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2401; id <= 2407; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2501; id <= 2509; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2601; id <= 2605; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2701; id <= 2709; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2801; id <= 2808; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 2901; id <= 2907; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3001; id <= 3011; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3101; id <= 3106; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3201; id <= 3208; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3301; id <= 3308; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3401; id <= 3409; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3501; id <= 3507; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3601; id <= 3606; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3701; id <= 3705; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3801; id <= 3807; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 3901; id <= 3907; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 4001; id <= 4005; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);
            for (var id = 4101; id <= 4104; id++) m.DeleteData(table: "servicios", keyColumn: "id", keyValue: id);

            // Quitar rubros nuevos (6-41)
            for (short id = 6; id <= 41; id++) m.DeleteData(table: "rubros", keyColumn: "id", keyValue: id);
        }
    }
}
