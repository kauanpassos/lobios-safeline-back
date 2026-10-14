# SafeLine API

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Status](https://img.shields.io/badge/status-em%20desenvolvimento-yellow)
![License](https://img.shields.io/badge/license-interno-lightgrey)

API RESTful do **SafeLine**, plataforma de denúncias corporativas destinada ao recebimento, processamento e acompanhamento de ocorrências sensíveis.

O sistema foi desenvolvido com foco em **privacidade, controle de acesso, rastreabilidade e proteção dos dados**. As denúncias são identificadas por um protocolo público, cujo valor em texto puro não é persistido.

## Visão geral

A API disponibiliza dois fluxos principais:

- **Área pública:** criação de denúncias e consulta de casos por protocolo.
- **Área administrativa:** autenticação, consulta e gerenciamento dos casos.

O protocolo é apresentado ao denunciante somente no momento da criação e armazenado no banco exclusivamente em formato de hash SHA-256.

A arquitetura separa regras de negócio, endpoints, infraestrutura e persistência, mantendo o acesso ao Firestore centralizado e controlado.

## Stack

| Tecnologia | Utilização |
| --- | --- |
| .NET 10 / ASP.NET Core | API e pipeline HTTP |
| Minimal APIs | Definição dos endpoints REST |
| Google Cloud Firestore | Persistência dos casos |
| Google Cloud Storage | Armazenamento de anexos |
| Firebase Authentication / Admin SDK | Autenticação de usuários e integração com Firebase |
| JWT Bearer | Emissão e validação de tokens para rotas protegidas |
| Cloudflare Turnstile | Proteção contra automação e bots |
| FluentValidation | Validação de dados de entrada |
| Serilog | Logging estruturado |
| OpenAPI / Swagger | Documentação da API em desenvolvimento |
| SHA-256 | Hash do protocolo público |

## Arquitetura

```text
HTTP Request
     │
     ▼
Exception Handling / Forwarded Headers
     │
     ▼
CORS / Rate Limiting / JWT
     │
     ▼
Features
Endpoints / Handlers
     │
     ▼
Infrastructure / Repositories
     ├── Google Cloud Firestore
     └── Google Cloud Storage (anexos)
```

### Estrutura do projeto

```text
src/SafeLine.Api
├── Domain/             Entidades e regras de domínio
├── Features/           Casos de uso e endpoints
├── Infrastructure/     Firestore e serviços externos
├── Middlewares/        Middlewares globais
├── Shared/             Utilitários compartilhados
└── Program.cs          Configuração e pipeline da aplicação
```

## Funcionalidades

* Cadastro e autenticação de usuários administrativos.
* Emissão de JWT para acesso à área administrativa.
* Criação pública de denúncias.
* Envio e armazenamento de anexos no Google Cloud Storage.
* Troca de mensagens vinculadas aos casos.
* Validação de Cloudflare Turnstile.
* Geração de protocolo público.
* Consulta de casos por protocolo.
* Listagem administrativa paginada.
* Atualização do status dos casos.
* Registro da data de atualização dos casos.
* Respostas públicas com exposição mínima de dados.
* Endpoint de health check para monitoramento e deploy.

## Segurança

### CORS

Em `Development`, a API aceita chamadas HTTP originadas de endereços loopback (`localhost`, `127.0.0.1` e IPv6 local) em qualquer porta, permitindo usar as portas dinâmicas do Vite. Em produção, somente `https://safeline-lobios.web.app` é autorizado.

### Autenticação e autorização

A API utiliza Firebase para autenticação e JWT Bearer para autorização das rotas administrativas.

O segredo utilizado para assinatura dos tokens:

* Deve possuir no mínimo 32 caracteres.
* Não pode estar definido diretamente no código-fonte.
* Deve ser fornecido por variável de ambiente ou mecanismo de gerenciamento de secrets.

Os tokens validam:

* Assinatura.
* Issuer.
* Audience.
* Validade.

As rotas exclusivas de administração exigem a policy `AdminOnly` e a role `Admin`. Em produção, as contas de RH são provisionadas separadamente por `HrSettings:AuthorizedEmails` e recebem a role `HR`, enquanto gestores especializados podem ser provisionados em `HrManagerSettings:AuthorizedEmails` com a role `HR_MANAGER`. Se um endereço estiver em mais de uma allowlist, a precedência é `Admin` > `HR_MANAGER` > `HR` > `User`.

O acesso administrativo é limitado aos e-mails definidos em `AdminSettings__AuthorizedEmails`. Não inclua endereços de RH nessa lista.
Em produção, contas privilegiadas não podem ser criadas pelo cadastro público e só recebem a role após o Firebase confirmar o endereço (`emailVerified`). Cadastre previamente essas contas no provedor de identidade. Em ambiente `Development`, a role é mockada pelo domínio: qualquer endereço `@lobios.com.br` (incluindo `kauan.passos@lobios.com.br`) recebe `HR`; quando o endereço também estiver em `HrManagerSettings:AuthorizedEmails`, a role resultante será `HR_MANAGER`; qualquer outro domínio recebe `User`, sem depender de verificação ou das allowlists locais.

### Rate Limiting

As rotas públicas utilizam a política `StrictPublicPolicy`, configurada com:

* 5 requisições por IP.
* Janela deslizante de 1 minuto.
* Sem fila de requisições.
* Resposta `429 Too Many Requests` quando o limite é excedido.

A política é aplicada principalmente aos fluxos de autenticação, criação e consulta de denúncias.

### Proteção contra IP spoofing

Em ambientes atrás de proxy, como o Render, os cabeçalhos `X-Forwarded-For` e `X-Forwarded-Proto` são processados com limite de um salto (`ForwardLimit = 1`).

Isso evita confiar indiscriminadamente em cadeias arbitrárias de cabeçalhos encaminhados.

### Cloudflare Turnstile

A criação de denúncias pode exigir validação do Cloudflare Turnstile.

O token recebido do cliente é validado no backend antes da criação do caso, incluindo a validação da origem configurada para a aplicação.

### Tratamento de erros

O `ExceptionHandlingMiddleware` centraliza o tratamento de exceções não tratadas.

Detalhes técnicos e stack traces permanecem restritos aos logs do servidor. As respostas HTTP utilizam `ProblemDetails`, evitando a exposição de informações internas ao cliente.

### Credenciais

Credenciais do Google Cloud não devem ser armazenadas no repositório.

Em produção, utilize:

```text
GCP_CREDENTIALS
```

A variável deve conter o JSON completo da service account como secret.

O arquivo `gcp-key.json` não faz parte da aplicação e não deve ser criado ou versionado.

## Configuração

As configurações hierárquicas do .NET podem ser definidas por variáveis de ambiente utilizando `__` como separador.

| Variável                             | Obrigatória           | Descrição                                     |
| ------------------------------------ | --------------------- | --------------------------------------------- |
| `JwtSettings__Secret`                | Sim                   | Segredo HMAC do JWT. Mínimo de 32 caracteres. |
| `JwtSettings__Issuer`                | Sim                   | Emissor esperado do token.                    |
| `JwtSettings__Audience`              | Sim                   | Público esperado do token.                    |
| `JwtSettings__ExpirationInMinutes`   | Não                   | Validade do JWT em minutos.                   |
| `GCP_CREDENTIALS`                    | Sim                   | JSON da service account do Google Cloud.      |
| `Firebase__ProjectId`                | Sim                   | ID do projeto Firebase/GCP.                   |
| `AdminSettings__AuthorizedEmails__0` | Sim                   | E-mail autorizado para acesso administrativo. |
| `AdminSettings__AuthorizedEmails__1` | Não                   | E-mail administrativo adicional.              |
| `HrSettings__AuthorizedEmails__0`    | Não                   | E-mail autorizado para o perfil RH.            |
| `HrSettings__AuthorizedEmails__1`    | Não                   | E-mail RH adicional.                           |
| `Turnstile__SecretKey`               | Conforme configuração | Chave secreta do Cloudflare Turnstile.        |
| `ASPNETCORE_URLS`                    | Render                | URL de escuta da aplicação.                   |

> **Importante:** Nunca versione tokens, chaves privadas, credenciais GCP/Firebase ou outros secrets.

## Execução local

### Pré-requisitos

* .NET SDK 10.0.
* Projeto Firebase/Google Cloud configurado.
* Firestore habilitado.
* Service account com as permissões necessárias.
* Credenciais configuradas localmente.
* Credenciais do Cloudflare Turnstile, quando habilitado.

### Configuração

Utilizando .NET User Secrets:

```bash
dotnet user-secrets --project src/SafeLine.Api set "JwtSettings:Secret" "seu-segredo-local-com-pelo-menos-32-caracteres"
dotnet user-secrets --project src/SafeLine.Api set "JwtSettings:Issuer" "SafeLineAPI"
dotnet user-secrets --project src/SafeLine.Api set "JwtSettings:Audience" "SafeLineFrontend"
dotnet user-secrets --project src/SafeLine.Api set "GCP_CREDENTIALS" "<JSON_COMPLETO_DA_SERVICE_ACCOUNT>"
```

Também é possível utilizar variáveis de ambiente locais.

### Build e execução

```bash
dotnet restore SafeLine.slnx
dotnet build SafeLine.slnx
dotnet run --project src/SafeLine.Api
```

Em ambiente de desenvolvimento, a documentação Swagger estará disponível na porta configurada pela aplicação.

Health check:

```http
GET /health
```

## Deploy

A aplicação possui `Dockerfile` para execução em plataformas compatíveis, como Render.

Para produção:

1. Configure as variáveis de ambiente necessárias.
2. Armazene credenciais exclusivamente como secrets.
3. Exponha a porta `8080`.
4. Configure o health check para `GET /health`.
5. Mantenha o Swagger desabilitado em produção, salvo necessidade específica.

## Endpoints

| Método  | Rota                              | Acesso  | Descrição                         |
| ------- | --------------------------------- | ------- | --------------------------------- |
| `GET`   | `/health`                         | Público | Health check da aplicação.        |
| `POST`  | `/api/auth/register`              | Público | Cadastro de usuário.              |
| `POST`  | `/api/auth/login`                 | Público | Autenticação e emissão de JWT.    |
| `POST`  | `/api/v1/cases`                   | Público | Criação de denúncia.              |
| `GET`   | `/api/v1/cases/{protocol}`        | Público | Consulta de caso por protocolo.   |
| `GET`    | `/api/v1/admin/cases?limit=50`                 | `Admin`, `HR` | Lista os casos mais recentes com datas, status, prioridade e atribuições. |
| `GET`    | `/api/v1/admin/cases/{id}/status-history`      | `Admin`, `HR` | Consulta até 50 alterações recentes de status. |
| `PATCH`  | `/api/v1/admin/cases/{id}/status`               | `Admin`, `HR` | Atualiza o status e registra o histórico. |
| `PATCH`  | `/api/v1/admin/cases/{id}/priority`             | `Admin`, `HR` | Atualiza a prioridade do caso. |
| `POST`   | `/api/cases/{id}/assign`                        | `Admin`, `HR` | Adiciona um responsável ao caso. |
| `DELETE` | `/api/v1/cases/{id}`                            | `Admin`        | Exclui um caso. |

O parâmetro `limit` da listagem administrativa aceita valores entre `1` e `100`, com valor padrão de `50`. O dashboard agrega os registros carregados nessa resposta e não representa totais históricos da base.

## Desenvolvimento

Utilize branches curtas e Pull Requests com escopo bem definido.

### Commits

O projeto utiliza Conventional Commits:

```text
feat: add case endpoint
fix: validate jwt secret
refactor: simplify case repository
docs: update deployment guide
```

### Pull Requests

Cada PR deve:

* Descrever o problema e a solução.
* Informar as principais alterações.
* Descrever como validar a mudança.
* Incluir testes quando aplicável.
* Não conter credenciais ou dados sensíveis.
* Manter escopo bem definido.
* Passar por revisão antes do merge.

### Code Review

Durante a revisão, considere:

* Regras de negócio.
* Segurança.
* Validação de entrada.
* Tratamento de erros.
* Exposição de dados.
* Separação de responsabilidades.
* Legibilidade e manutenibilidade.
* Performance.
* Cobertura de testes.
* Compatibilidade com a arquitetura existente.

## Boas práticas

### DTOs

Entidades de domínio não devem ser expostas diretamente pela API. Utilize DTOs para definir explicitamente os dados de entrada e saída.

### Validação

Dados recebidos pela API devem ser validados antes da execução das regras de negócio.

### Tratamento de erros

Respostas de erro devem utilizar códigos HTTP apropriados e não expor stack traces, credenciais ou detalhes internos.

### Responsabilidade única

Classes e métodos devem possuir responsabilidades bem definidas. Evite métodos extensos, duplicação e abstrações desnecessárias.

### Dependências

Novas dependências devem ser adicionadas somente quando houver necessidade técnica clara, considerando manutenção, segurança, licença e impacto no projeto.

## Testes

Novas funcionalidades e correções devem possuir testes quando aplicável.

Priorizar:

1. Regras de negócio.
2. Serviços.
3. Endpoints críticos.
4. Fluxos de segurança.

Os testes devem ser executados antes da abertura do Pull Request.

## Checklist

Antes de abrir um Pull Request:

```text
[ ] Código compilando
[ ] Testes executados
[ ] Sem warnings relevantes introduzidos
[ ] Sem credenciais ou secrets
[ ] Validações implementadas
[ ] Tratamento de erros revisado
[ ] Dados sensíveis não expostos
[ ] Conventional Commit utilizado
[ ] Branch seguindo o padrão
[ ] PR revisado
```

## Status

**Em desenvolvimento.**

Alterações que afetem contratos da API, arquitetura, segurança ou regras de negócio devem ser avaliadas antes da implementação.
