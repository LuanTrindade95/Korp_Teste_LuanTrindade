import { Component, inject, OnDestroy, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { CarregandoService } from './core/services/carregando';
import { MonitorSaudeService } from './core/services/monitor-saude';

/**
 * Casca da aplicação: barra de navegação, indicador global de carregamento e o aviso
 * de indisponibilidade dos serviços.
 *
 * Ciclos de vida usados aqui:
 * - `ngOnInit` liga o monitoramento periódico de saúde dos microsserviços;
 * - `ngOnDestroy` desliga esse monitoramento, evitando que o polling continue rodando.
 */
@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App implements OnInit, OnDestroy {
  private readonly monitor = inject(MonitorSaudeService);
  private readonly carregandoService = inject(CarregandoService);

  /** Estado de saúde dos dois microsserviços. */
  protected readonly saude = this.monitor.estado;

  /** Indica se há requisições HTTP em andamento. */
  protected readonly carregando = this.carregandoService.ativo;

  /** @inheritdoc */
  ngOnInit(): void {
    this.monitor.iniciar();
  }

  /** @inheritdoc */
  ngOnDestroy(): void {
    this.monitor.parar();
  }
}
