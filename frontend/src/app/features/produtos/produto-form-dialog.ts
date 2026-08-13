import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { finalize } from 'rxjs';
import { ProdutosApi } from '../../core/api/produtos-api';
import { ErroApi } from '../../core/models/comum';
import { Produto } from '../../core/models/produto';
import { NotificacaoService } from '../../core/services/notificacao';

/** Dados recebidos pelo diálogo: o produto a editar, ou `null` para um cadastro novo. */
export interface DadosProdutoDialog {
  produto: Produto | null;
}

/** Formulário de cadastro e edição de produto. */
@Component({
  selector: 'app-produto-form-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
  ],
  templateUrl: './produto-form-dialog.html',
  styleUrl: './produto-form-dialog.scss',
})
export class ProdutoFormDialog {
  private readonly api = inject(ProdutosApi);
  private readonly notificacao = inject(NotificacaoService);
  private readonly fb = inject(FormBuilder);

  /** Referência ao diálogo; devolve `true` quando algo foi gravado. */
  protected readonly dialogRef = inject<MatDialogRef<ProdutoFormDialog, boolean>>(MatDialogRef);

  private readonly dados = inject<DadosProdutoDialog>(MAT_DIALOG_DATA);

  /** Produto em edição, ou `null` no cadastro. */
  protected readonly produto = this.dados.produto;

  /** Indica se a gravação está em andamento. */
  protected readonly salvando = signal(false);

  /** Erro devolvido pelo servidor na última tentativa de gravação. */
  protected readonly erro = signal<ErroApi | null>(null);

  /** Formulário reativo com as regras de validação do produto. */
  protected readonly formulario = this.fb.nonNullable.group({
    codigo: [
      this.produto?.codigo ?? '',
      [Validators.required, Validators.maxLength(30)],
    ],
    descricao: [
      this.produto?.descricao ?? '',
      [Validators.required, Validators.maxLength(160)],
    ],
    saldo: [
      this.produto?.saldo ?? 0,
      [Validators.required, Validators.min(0), Validators.max(1_000_000)],
    ],
  });

  /** Envia o formulário, criando ou atualizando o produto. */
  protected salvar(): void {
    if (this.formulario.invalid || this.salvando()) {
      this.formulario.markAllAsTouched();
      return;
    }

    this.salvando.set(true);
    this.erro.set(null);

    const valor = this.formulario.getRawValue();
    const requisicao = this.produto
      ? this.api.atualizar(this.produto.id, valor)
      : this.api.criar(valor);

    requisicao.pipe(finalize(() => this.salvando.set(false))).subscribe({
      next: () => {
        this.notificacao.sucesso(
          this.produto ? 'Produto atualizado.' : 'Produto cadastrado com sucesso.',
        );
        this.dialogRef.close(true);
      },
      error: (falha: ErroApi) => this.erro.set(falha),
    });
  }
}
