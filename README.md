# SafeLine Backend

Backend da plataforma SafeLine, responsável pelo recebimento, armazenamento e consulta de denúncias, com foco em anonimato, segurança e proteção dos dados.

## Stack

* .NET Minimal APIs
* Google Cloud Firestore
* Cloudflare Turnstile
* SHA-256
* Swagger / OpenAPI

## Arquitetura

O projeto utiliza separação de responsabilidades para evitar acoplamento entre os endpoints, regras de negócio e persistência.

```text
SafeLine.Api
├── Endpoints
├── Domain
├── DTOs
├── Repositories
├── Services
├── Helpers
└── Program.cs
```

Fluxo principal:

```text
HTTP Request
    ↓
Endpoint
    ↓
Service / Regra de negócio
    ↓
Repository
    ↓
Firestore
```

Os endpoints não devem acessar diretamente o banco de dados.

## Segurança

A segurança é um requisito fundamental do projeto.

### Protocolos

O protocolo apresentado ao denunciante nunca é armazenado em texto puro.

```text
Protocolo
    ↓
SHA-256
    ↓
Hash armazenado no Firestore
```

Na consulta, o protocolo recebido é convertido novamente em SHA-256 e utilizado para localizar a denúncia.

### Rate Limiting

As rotas públicas devem utilizar Rate Limiting para reduzir ataques de força bruta, abuso e requisições automatizadas.

### Cloudflare Turnstile

A criação de denúncias exige validação do Cloudflare Turnstile para reduzir spam e automações maliciosas.

### Segredos

Credenciais e informações sensíveis não devem ser versionadas.

Exemplos:

```text
firebase-credentials.json
GOOGLE_APPLICATION_CREDENTIALS
Chaves de API
Tokens
Secrets
```

Antes de qualquer commit, deve-se verificar se nenhum segredo foi incluído no repositório.

## API

### Criar denúncia

```http
POST /api/v1/reports
```

Responsabilidades:

1. Validar os dados de entrada.
2. Validar o token do Turnstile.
3. Gerar o protocolo.
4. Gerar o hash SHA-256.
5. Persistir a denúncia.
6. Retornar o protocolo ao denunciante.

### Consultar denúncia

```http
GET /api/v1/reports/{protocol}
```

Responsabilidades:

1. Receber o protocolo.
2. Gerar o hash SHA-256.
3. Consultar o Firestore pelo hash.
4. Retornar somente os dados permitidos pelo DTO de resposta.

Informações internas do banco não devem ser expostas pela API.

## Ambiente de Desenvolvimento

### Pré-requisitos

* .NET SDK compatível com o projeto
* Projeto Firebase / Google Cloud configurado
* Credenciais do Google Cloud
* Credenciais do Cloudflare Turnstile

### Configuração

Clone o repositório:

```bash
git clone <URL_DO_REPOSITORIO>
cd <DIRETORIO_DO_PROJETO>
```

Configure o arquivo de credenciais:

```text
firebase-credentials.json
```

O arquivo deve permanecer fora do controle de versão.

Configure a variável:

```text
GOOGLE_APPLICATION_CREDENTIALS
```

Execute a aplicação:

```bash
dotnet run --project src/SafeLine.Api
```

Swagger:

```text
http://localhost:5016/swagger
```

## Git e GitHub

O projeto utiliza desenvolvimento baseado em branches e Pull Requests. Alterações não devem ser realizadas diretamente na `main`.

### Branches

As branches devem seguir o padrão:

```text
feat/<descricao>
fix/<descricao>
refactor/<descricao>
chore/<descricao>
docs/<descricao>
test/<descricao>
```

Exemplos:

```text
feat/create-report
fix/turnstile-validation
refactor/report-repository
chore/update-dependencies
docs/update-readme
test/report-endpoints
```

Utilizar nomes curtos, descritivos e em inglês.

### Tipos de Branch

| Prefixo     | Uso                                        |
| ----------- | ------------------------------------------ |
| `feat/`     | Nova funcionalidade                        |
| `fix/`      | Correção de bug                            |
| `refactor/` | Refatoração sem alteração de comportamento |
| `chore/`    | Manutenção, configuração ou dependências   |
| `docs/`     | Documentação                               |
| `test/`     | Criação ou alteração de testes             |

## Conventional Commits

Os commits devem seguir o padrão Conventional Commits.

Formato:

```text
<type>: <description>
```

Principais tipos:

| Tipo       | Uso                     |
| ---------- | ----------------------- |
| `feat`     | Nova funcionalidade     |
| `fix`      | Correção de bug         |
| `refactor` | Refatoração             |
| `perf`     | Melhoria de performance |
| `test`     | Testes                  |
| `docs`     | Documentação            |
| `chore`    | Manutenção              |
| `build`    | Build ou dependências   |
| `ci`       | CI/CD                   |

Exemplos:

```text
feat: add report creation endpoint
fix: validate expired turnstile token
refactor: extract protocol hash generation
test: add report endpoint tests
docs: update backend setup
chore: update firestore dependency
ci: add backend build workflow
```

Commits devem ser pequenos, objetivos e representar uma alteração lógica única.

## Pull Requests

Todo Pull Request deve:

* Ter título objetivo.
* Descrever o problema e a solução.
* Informar alterações relevantes.
* Informar como testar.
* Incluir testes quando aplicável.
* Não conter credenciais ou dados sensíveis.
* Passar por revisão antes do merge.

Evitar Pull Requests que misturem funcionalidades, correções e refatorações sem relação entre si.

## Code Review

Durante a revisão, devem ser avaliados principalmente:

* Correção da regra de negócio.
* Segurança.
* Tratamento de erros.
* Validação de entrada.
* Exposição de dados.
* Separação de responsabilidades.
* Qualidade e legibilidade do código.
* Cobertura de testes.
* Impacto em performance.
* Compatibilidade com a arquitetura existente.

O objetivo do Code Review não é apenas encontrar erros, mas garantir consistência e manutenibilidade do código.

## Boas Práticas

### DTOs

Entidades de domínio não devem ser retornadas diretamente pela API.

Utilize DTOs para controlar explicitamente os dados expostos.

### Validação

Dados de entrada devem ser validados antes da execução das regras de negócio.

### Tratamento de erros

Erros devem possuir respostas HTTP apropriadas e não devem expor informações internas, stack traces ou detalhes sensíveis em ambiente de produção.

### Responsabilidade única

Classes e métodos devem possuir responsabilidades bem definidas.

Evitar métodos extensos e classes que concentrem múltiplas responsabilidades.

### Dependências

Novas dependências devem ser adicionadas somente quando houver necessidade técnica clara.

Antes de adicionar um pacote, avaliar:

* Manutenção do projeto.
* Licença.
* Segurança.
* Comunidade.
* Necessidade real no projeto.

### Código

Utilizar nomes descritivos e manter o código simples.

Evitar:

* Código duplicado.
* Abstrações prematuras.
* Comentários que apenas descrevem o código.
* Métodos excessivamente complexos.
* Configurações sensíveis no código-fonte.

## Testes

Novas funcionalidades e correções devem possuir testes quando aplicável.

Priorizar:

1. Regras de negócio.
2. Serviços.
3. Endpoints críticos.
4. Fluxos de segurança.

Os testes devem ser executados antes da abertura do Pull Request.

## Checklist antes do PR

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
[ ] PR revisado antes do merge
```

## Status

Backend em desenvolvimento.

Alterações na arquitetura, segurança ou contratos da API devem ser discutidas antes da implementação.
