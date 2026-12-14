# Database standard

Factory metadata uses SQLite. Generated pilots use SQLite. PostgreSQL is allowed when a host exists and the connection string contains `Host=`.

Do not generate `DROP`, `ALTER`, `GRANT`, `EXEC`, `INSERT`, `UPDATE`, or `DELETE` in a blueprint script. The safety check looks for those words.

Do not copy SQL Server procedure bodies from TG-iPASS or Meghalaya, or PostgreSQL function bodies from Nivesh Mitra, unless the text is in the workspace and a person has approved that citation. Most of those bodies are not in Git.

Table and column names in the pilot are snake_case in SQL and Pascal case on the EF entity.
