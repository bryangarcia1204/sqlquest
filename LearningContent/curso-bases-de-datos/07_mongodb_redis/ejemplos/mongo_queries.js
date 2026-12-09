// mongo_queries.js — Consultas para practicar en mongosh (Módulo 07)
//
// Cómo usar este archivo:
//   1. Instala MongoDB y abre mongosh:  mongosh "mongodb://localhost:27017"
//   2. Crea la base y carga los datos:  use curso
//   3. Pega los bloques siguientes uno a uno (o ejecuta el archivo con:
//      mongosh "mongodb://localhost:27017/curso" mongo_queries.js
//      si antes cargaste los documentos con insertMany).

use curso

// ------------------------------------------------------------------
// 0) Carga inicial de los datos (30 empleados de practica/datos/)
//    Copia aquí el contenido del array JSON de empleados.json, o usa
//    el script Python mongodb_pymongo.py, que lo carga por ti.
// ------------------------------------------------------------------

// ------------------------------------------------------------------
// 1) CRUD básico
// ------------------------------------------------------------------

// INSERT: un documento nuevo
db.empleados.insertOne({
  id_empleado: 999,
  nombre: "Contratado Demo",
  departamento: "IT",
  salario: 2500,
  habilidades: ["Python"],
  proyectos: [],
  activo: true
})

// SELECT * FROM empleados (los primeros 5)
db.empleados.find().limit(5)

// SELECT * WHERE salario > 3500
db.empleados.find({ salario: { $gt: 3500 } })

// SELECT nombre, salario WHERE departamento = "IT" (proyección)
db.empleados.find(
  { departamento: "IT" },
  { _id: 0, nombre: 1, salario: 1 }
)

// SELECT ... WHERE departamento IN ("IT", "Finanzas")
db.empleados.find({ departamento: { $in: ["IT", "Finanzas"] } })

// SELECT ... WHERE activo = true AND salario >= 3000
db.empleados.find({ activo: true, salario: { $gte: 3000 } })

// UPDATE ... SET salario = 2700 WHERE id_empleado = 999
db.empleados.updateOne({ id_empleado: 999 }, { $set: { salario: 2700 } })

// UPDATE masivo: desactivar a quienes ganen menos de 2000
db.empleados.updateMany({ salario: { $lt: 2000 } }, { $set: { activo: false } })

// DELETE WHERE id_empleado = 999
db.empleados.deleteOne({ id_empleado: 999 })

// COUNT: SELECT COUNT(*) FROM empleados WHERE activo = true
db.empleados.countDocuments({ activo: true })

// ------------------------------------------------------------------
// 2) Agregaciones (el GROUP BY de MongoDB)
// ------------------------------------------------------------------

// Salario medio y conteo por departamento (WHERE + GROUP BY + ORDER BY)
db.empleados.aggregate([
  { $match: { activo: true } },
  { $group: { _id: "$departamento", media: { $avg: "$salario" }, n: { $sum: 1 } } },
  { $sort: { media: -1 } }
])

// Equivalente de HAVING: solo departamentos con media > 3000
db.empleados.aggregate([
  { $match: { activo: true } },
  { $group: { _id: "$departamento", media: { $avg: "$salario" } } },
  { $match: { media: { $gt: 3000 } } },
  { $sort: { media: -1 } }
])

// $unwind: cuántos empleados tienen cada habilidad (el array se expande)
db.empleados.aggregate([
  { $unwind: "$habilidades" },
  { $group: { _id: "$habilidades", n: { $sum: 1 } } },
  { $sort: { n: -1 } }
])

// Total de horas por empleado sumando sus proyectos anidados
db.empleados.aggregate([
  { $unwind: "$proyectos" },
  { $group: { _id: "$nombre", total_horas: { $sum: "$proyectos.horas" } } },
  { $sort: { total_horas: -1 } },
  { $limit: 5 }
])

// ------------------------------------------------------------------
// 3) Índices y plan de ejecución
// ------------------------------------------------------------------

// Índice simple y compuesto
db.empleados.createIndex({ departamento: 1 })
db.empleados.createIndex({ salario: -1, departamento: 1 })

// ¿Usa el índice? (compara IXSCAN frente a COLLSCAN en la salida)
db.empleados.find({ departamento: "IT" }).explain("executionStatus")

// Listar los índices de la colección
db.empleados.getIndexes()
