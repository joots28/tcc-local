# Arquitetura da versão local

## Componentes

1. React/Vite entrega a interface no navegador.
2. ASP.NET Core concentra autenticação, validação, autorização e regras de negócio.
3. Entity Framework Core acessa um banco SQLite local.

## Persistência

O arquivo padrão fica em `backend/ChurchManager.Api/data/churchmanager.db`. O caminho pode ser alterado por `Database:Path` ou `CHURCHMANAGER_DB_PATH`. A API cria o diretório e o banco automaticamente quando `Database:AutoCreate` está habilitado.

## Isolamento por igreja

As entidades operacionais possuem `ChurchId`. Os controllers filtram as consultas e limitam gravações à igreja associada ao token autenticado. A interface não acessa o SQLite diretamente.

## Execução

Frontend: `http://localhost:5173`.

API: `http://localhost:5080`.

Swagger: `http://localhost:5080/swagger`.

## Limites

SQLite atende a execução local e persistência em um único computador. O arquivo não é um serviço de sincronização e não deve ser aberto simultaneamente por cópias independentes da aplicação em computadores diferentes.