# Regras de negócio — cadastro e acesso

- O cadastro público cria sempre um usuário pessoal com papel `Membro`.
- O cadastro de membro exige uma igreja existente e ativa.
- O usuário administrador utiliza sua própria conta; não há credencial compartilhada da instituição.
- A criação pública de igrejas está desativada (`Auth:AllowPublicChurchRegistration=false`).
- O login institucional está desativado (`Auth:AllowInstitutionalLogin=false`).
- O acesso aos dados é delimitado pelo `ChurchId` associado ao usuário autenticado.
- A senha de uma nova conta deve ter no mínimo 8 caracteres.

A base de demonstração é inicializada com uma igreja fictícia e uma conta administrativa individual. A gestão de criação de instituições pela administração da plataforma deve ser mantida em fluxo separado, não no formulário público de cadastro.