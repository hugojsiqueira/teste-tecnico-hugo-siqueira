# Agenda de test drives — React

Inicie primeiro Oracle e a API, seguindo as instruções do [README principal](../README.md).

```bash
cd frontend
npm install
npm run dev
```

Abra http://localhost:5173. O Vite encaminha as requisições relativas `/api` ao backend na porta 5080; não é preciso CORS para esse fluxo de desenvolvimento. Utilize Node.js 22.12+.

Selecione a concessionária, filtre a lista, cadastre um test drive ou registre o motivo de um cancelamento. Horários são informados e exibidos no fuso da concessionária; regras e disponibilidade são verificadas novamente pela API. Também há um formulário de cadastro de veículos.

```bash
npm run build
npm run preview
```

O build gera `dist/`. Não use o servidor Vite em produção. Para um deploy futuro, use um servidor estático e reverse proxy para `/api`, além de autenticação e proteção dos dados dos clientes.
