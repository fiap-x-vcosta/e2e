# language: pt
Funcionalidade: Backoffice no compose e2e
  Como sistema FIAP X
  Quero administrar planos de usuários pela borda pública /bff-admin
  Para validar o papel admin e a troca de plano no compose

  Cenário: Administrador encontra o usuário e troca o plano
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    Quando faço login no backoffice como administrador
    Então o token do backoffice tem role "admin"
    E a listagem do backoffice mostra o usuário com plano "minimo"
    Quando atribuo o plano "padrao" ao usuário no backoffice
    Então a listagem do backoffice mostra o usuário com plano "padrao"
    E os limites efetivos do usuário são os do plano "padrao"

  Cenário: Usuário comum não acessa o backoffice
    Dado que o compose e2e está saudável
    Quando registro um usuário com senha "senha-teste"
    Então recebo um JWT com subject do usuário
    E o token do usuário tem role "user"
    E o login no backoffice com a conta do usuário responde 403
    E a listagem do backoffice com o token do usuário responde 403
    E a atribuição do plano "maximo" com o token do usuário responde 403
    E o plano efetivo do usuário é "minimo"

  Cenário: Backoffice exige autenticação
    Dado que o compose e2e está saudável
    Então a listagem do backoffice sem token responde 401
