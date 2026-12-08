import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RequestsPage } from './requests/requests-page';

@Component({
  selector: 'app-root',
  imports: [RequestsPage],
  template: '<app-requests-page />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {}
