-- Reporte informativo del esquema: tablas, FKs con cardinalidad, tablas N:M, PK/UNIQUE, CHECK y DEFAULT.
SET NOCOUNT ON; USE ProviEmpleaDB;
PRINT '=== TABLAS (filas)';
SELECT t.name AS Tabla, SUM(p.rows) AS Filas FROM sys.tables t JOIN sys.partitions p ON p.object_id=t.object_id AND p.index_id IN (0,1) GROUP BY t.name ORDER BY t.name;
PRINT '=== FOREIGN KEYS y cardinalidad';
SELECT fk.name AS FK, OBJECT_NAME(fk.referenced_object_id) AS Padre, OBJECT_NAME(fk.parent_object_id) AS Hijo,
  c.name AS Columna, fk.delete_referential_action_desc AS OnDelete,
  CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
        WHERE i.object_id=fk.parent_object_id AND i.is_unique=1
          AND (SELECT COUNT(*) FROM sys.index_columns x WHERE x.object_id=i.object_id AND x.index_id=i.index_id)=1
          AND ic.column_id=fkc.parent_column_id) THEN '1:1' ELSE '1:N' END AS Cardinalidad,
  fk.is_disabled AS Deshab, fk.is_not_trusted AS NoConfiable
FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id=fk.object_id
JOIN sys.columns c ON c.object_id=fkc.parent_object_id AND c.column_id=fkc.parent_column_id ORDER BY Padre, Hijo;
PRINT '=== TABLAS PUENTE N:M (UNIQUE compuesto sobre 2+ columnas FK)';
SELECT OBJECT_NAME(i.object_id) AS Tabla, i.name AS Indice, STRING_AGG(c.name, ', ') AS Columnas
FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE i.is_unique=1 AND i.is_primary_key=0 AND EXISTS (SELECT 1 FROM sys.foreign_key_columns f WHERE f.parent_object_id=ic.object_id AND f.parent_column_id=ic.column_id)
GROUP BY i.object_id, i.name HAVING COUNT(*)>=2;
PRINT '=== PK / UNIQUE';
SELECT OBJECT_NAME(kc.parent_object_id) AS Tabla, kc.type_desc AS Tipo, STRING_AGG(c.name, ', ') AS Columnas
FROM sys.key_constraints kc JOIN sys.index_columns ic ON ic.object_id=kc.parent_object_id AND ic.index_id=kc.unique_index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id GROUP BY kc.parent_object_id, kc.name, kc.type_desc ORDER BY 1,2;
PRINT '=== CHECK';
SELECT OBJECT_NAME(parent_object_id) AS Tabla, definition AS Regla, is_not_trusted AS NoConfiable FROM sys.check_constraints ORDER BY 1;
PRINT '=== DEFAULT';
SELECT OBJECT_NAME(d.parent_object_id) AS Tabla, c.name AS Columna, d.definition AS Valor FROM sys.default_constraints d JOIN sys.columns c ON c.object_id=d.parent_object_id AND c.column_id=d.parent_column_id ORDER BY 1,2;
