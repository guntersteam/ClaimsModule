import { execFileSync } from 'node:child_process';

/** Drops the throwaway database created for this run (decision F-3: a fresh database per run). */
export default function globalTeardown(): void {
  const database = process.env['E2E_DB_NAME'];
  const server = process.env['E2E_SQL_SERVER'] ?? '(localdb)\\MSSQLLocalDB';
  if (!database || !/^ClaimsModuleE2E_\d+$/.test(database)) {
    return;
  }
  const sql =
    `IF DB_ID('${database}') IS NOT NULL BEGIN ` +
    `ALTER DATABASE [${database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [${database}]; END`;
  try {
    execFileSync('sqlcmd', ['-S', server, '-E', '-b', '-Q', sql], { stdio: 'pipe' });
    console.log(`Dropped E2E database ${database}.`);
  } catch (error) {
    console.warn(`Could not drop E2E database ${database} on ${server}; drop it manually.`, error);
  }
}
