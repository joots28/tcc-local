# ChurchManager — versão local

Versão do TCC preparada para executar no computador, sem Supabase, PostgreSQL, Render ou outro serviço de banco remoto.

## Arquitetura

- **Frontend:** React 18 + JavaScript + Vite.
- **Backend:** C# + ASP.NET Core 8 + Entity Framework Core.
- **Banco de dados:** SQLite em arquivo local.
- **Comunicação:** navegador → API local → arquivo SQLite.

O banco é criado automaticamente na primeira inicialização em `backend/ChurchManager.Api/data/churchmanager.db`. O diretório é ignorado pelo Git, então os dados do computador não são enviados ao repositório.

## Requisitos

- Windows 10/11.
- .NET SDK 8.0.
- Node.js 20 ou superior.

## Como executar

1. Baixe ou clone este repositório.
2. Instale os requisitos acima.
3. Execute `iniciar-local.bat` na raiz do projeto.
4. Abra o endereço do frontend exibido no terminal: `http://localhost:5173`.

O script abre uma janela para a API (`http://localhost:5080`) e outra para o frontend. A primeira execução restaura os pacotes, cria o banco SQLite e insere dados fictícios para demonstração.

Também é possível iniciar manualmente:

**API** (na pasta `backend/ChurchManager.Api`):

```powershell
dotnet restore
dotnet run --urls http://localhost:5080
```

**Frontend** (na pasta `frontend`):

```powershell
npm install
npm run dev
```

## Dados iniciais de demonstração

Na primeira execução, a API cria uma igreja fictícia e duas contas de teste:

| Perfil | Usuário | Senha de demonstração |
|---|---|---|
| Administrador da igreja | `jonathan@churchmanager.com` | `Admin@2026Secure!` |
| Membro | `felippe@churchmanager.com` | `Membro@2026Secure!` |

Essas credenciais existem somente para a demonstração local. Não as reutilize em sistemas publicados nem cadastre dados pessoais ou financeiros reais nesse ambiente de teste.

## Onde os dados ficam

- Banco: `backend/ChurchManager.Api/data/churchmanager.db`.
- API: `http://localhost:5080`.
- Documentação da API: `http://localhost:5080/swagger`.
- Saúde da API: `http://localhost:5080/health`.
- Verificação de banco: `http://localhost:5080/health/ready`.

Para fazer backup, feche a API e copie o arquivo `churchmanager.db` para outro local seguro. Para restaurar, feche a API e substitua o arquivo pelo backup.

## Regras de cadastro e acesso

- O cadastro público cria somente contas pessoais com perfil inicial **Membro**.
- O cadastro exige a seleção de uma igreja ativa já existente.
- O acesso administrativo é feito com a conta pessoal do administrador; não existe login compartilhado da igreja.
- O cadastro público de igrejas e o login institucional estão desativados nesta versão local.
- Os dados de cada igreja continuam vinculados ao respectivo `ChurchId` na API.

A igreja fictícia inicial serve para a banca conseguir testar o fluxo de ponta a ponta. A criação de novas instituições deve permanecer sob um fluxo separado de administração da plataforma.

## Persistência e limitações

SQLite é um banco local em arquivo. Os dados persistem depois de fechar e abrir o programa, mas não são sincronizados automaticamente entre computadores. Para várias máquinas compartilharem o mesmo banco, seria necessário hospedar a API em um computador da rede e configurar acesso LAN, firewall e backup.

O esquema inicial é criado com `EnsureCreated` do Entity Framework Core. Alterações futuras nas entidades exigem uma migração SQLite versionada ou, em uma base descartável de demonstração, recriar o arquivo do banco. Não apague o arquivo se precisar preservar dados.

## Segurança

- Não publique o arquivo SQLite em GitHub.
- Não exponha a API diretamente à internet sem revisar autenticação, HTTPS, CORS, backups e configuração de segredos.
- O segredo JWT do `appsettings.json` é exclusivo para desenvolvimento local.
- Os dados da igreja demonstrativa são fictícios.

## Estrutura

```text
tcc-local/
├── frontend/                  # React + Vite
├── backend/
│   ├── ChurchManager.Api/     # API ASP.NET Core + SQLite
│   └── ChurchManager.Tests/   # Testes automatizados
├── docs/                      # Documentação técnica
└── iniciar-local.bat          # Inicialização no Windows
```


## Aplicativo Android (APK)

O projeto usa Capacitor para empacotar a interface React em um aplicativo Android. A API e o SQLite continuam no computador que funciona como servidor da rede local.

1. No Windows, execute `iniciar-servidor-rede.bat` no computador que contém o banco.
2. No celular, conecte-se à mesma rede Wi-Fi.
3. Abra o APK e, na tela de login, expanda **Configurar conexão com o computador**.
4. Informe o endereço da API, por exemplo `http://192.168.0.10:5080`, usando o IP local mostrado pelo Windows.
5. Salve o endereço e faça login normalmente.

O Android não abre diretamente o arquivo SQLite do Windows. Ele acessa a API pela rede local. O banco permanece no computador servidor.

## Aplicativo Windows (.exe)

O instalador Windows usa Electron para abrir a interface React e iniciar a API .NET localmente. O .NET é publicado como executável autocontido, então o usuário final não precisa instalar o SDK .NET.

O banco do aplicativo Windows fica na pasta de dados do usuário do Windows. Ele é independente do banco usado pelo servidor de rede, a menos que os dados sejam migrados manualmente.

## Gerar os instaladores no GitHub

A cada push na branch `main`, o workflow **Build installers** gera:
- `ChurchManager-Android-APK`: APK Android de demonstração (debug-signed).
- `ChurchManager-Windows-EXE`: instalador Windows NSIS.

Os arquivos ficam em **Actions → Build installers → Artifacts**. O APK de debug pode ser instalado manualmente em Android compatível, mas não é um pacote assinado para publicação na Play Store.

## Requisitos para desenvolvimento e compilação

- Node.js 24 (Capacitor 8 e Electron atuais).
- .NET SDK 8.
- Para abrir/compilar o projeto Android localmente: Android Studio e Android SDK.
- Para gerar o instalador Windows localmente: ambiente Windows.

A documentação oficial do Capacitor 8 exige Node.js 22 ou superior e Android Studio compatível. Consulte [Capacitor Android](https://capacitorjs.com/docs/v8/android) e [Configuração de ambiente](https://capacitorjs.com/docs/v8/getting-started/environment-setup).
