import { writeFileSync } from 'node:fs'
import { deflateRawSync } from 'node:zlib'

export type Celda = string | number

export function escribirLista(ruta: string, filas: Celda[][]) {
  const archivos = [
    archivo('[Content_Types].xml', tipos()),
    archivo('_rels/.rels', relacionesRaiz()),
    archivo('xl/workbook.xml', libro()),
    archivo('xl/_rels/workbook.xml.rels', relacionesLibro()),
    archivo('xl/styles.xml', estilos()),
    archivo('xl/worksheets/sheet1.xml', hoja(filas)),
  ]
  writeFileSync(ruta, comprimir(archivos))
}

function archivo(nombre: string, texto: string) {
  return { nombre, datos: Buffer.from(texto, 'utf8') }
}

function tipos() {
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="xml" ContentType="application/xml"/>
  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
  <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
</Types>`
}

function relacionesRaiz() {
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
</Relationships>`
}

function libro() {
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
  <sheets><sheet name="Lista" sheetId="1" r:id="rId1"/></sheets>
</workbook>`
}

function relacionesLibro() {
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
  <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
</Relationships>`
}

function estilos() {
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
  <fonts count="1"><font><sz val="11"/><name val="Calibri"/></font></fonts>
  <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
  <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
  <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
  <cellXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/></cellXfs>
</styleSheet>`
}

function hoja(filas: Celda[][]) {
  const filasXml = filas.map((fila, indice) => {
    const celdas = fila.map((valor, columna) => celda(columna, indice + 1, valor)).join('')
    return `<row r="${indice + 1}">${celdas}</row>`
  }).join('')
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
  <sheetData>${filasXml}</sheetData>
</worksheet>`
}

function celda(columna: number, fila: number, valor: Celda) {
  const ref = `${letra(columna)}${fila}`
  if (typeof valor === 'number') {
    return `<c r="${ref}"><v>${valor}</v></c>`
  }
  return `<c r="${ref}" t="inlineStr"><is><t>${xml(valor)}</t></is></c>`
}

function letra(indice: number) {
  return String.fromCharCode(65 + indice)
}

function xml(texto: string) {
  return texto.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
}

function comprimir(archivos: { nombre: string; datos: Buffer }[]) {
  const locales: Buffer[] = []
  const centrales: Buffer[] = []
  let desplazamiento = 0
  for (const archivoActual of archivos) {
    const nombre = Buffer.from(archivoActual.nombre, 'utf8')
    const comprimido = deflateRawSync(archivoActual.datos)
    const crc = crc32(archivoActual.datos)
    const local = Buffer.alloc(30)
    local.writeUInt32LE(0x04034b50, 0)
    local.writeUInt16LE(20, 4)
    local.writeUInt16LE(8, 8)
    local.writeUInt32LE(crc, 14)
    local.writeUInt32LE(comprimido.length, 18)
    local.writeUInt32LE(archivoActual.datos.length, 22)
    local.writeUInt16LE(nombre.length, 26)
    locales.push(local, nombre, comprimido)
    const central = Buffer.alloc(46)
    central.writeUInt32LE(0x02014b50, 0)
    central.writeUInt16LE(20, 4)
    central.writeUInt16LE(20, 6)
    central.writeUInt16LE(8, 10)
    central.writeUInt32LE(crc, 16)
    central.writeUInt32LE(comprimido.length, 20)
    central.writeUInt32LE(archivoActual.datos.length, 24)
    central.writeUInt16LE(nombre.length, 28)
    central.writeUInt32LE(desplazamiento, 42)
    centrales.push(central, nombre)
    desplazamiento += local.length + nombre.length + comprimido.length
  }
  const directorio = Buffer.concat(centrales)
  const fin = Buffer.alloc(22)
  fin.writeUInt32LE(0x06054b50, 0)
  fin.writeUInt16LE(archivos.length, 8)
  fin.writeUInt16LE(archivos.length, 10)
  fin.writeUInt32LE(directorio.length, 12)
  fin.writeUInt32LE(desplazamiento, 16)
  return Buffer.concat([...locales, directorio, fin])
}

function crc32(datos: Buffer) {
  let crc = 0xffffffff
  for (const byte of datos) {
    crc ^= byte
    for (let bit = 0; bit < 8; bit++) {
      crc = (crc >>> 1) ^ (0xedb88320 & -(crc & 1))
    }
  }
  return (crc ^ 0xffffffff) >>> 0
}
