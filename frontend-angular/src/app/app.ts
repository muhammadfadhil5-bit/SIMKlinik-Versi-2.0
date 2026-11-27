import { ViewportScroller } from '@angular/common';
import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Toast } from './shared/ui';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Toast],
  template: '<router-outlet /><app-toast />',
})
export class App {
  constructor() {
    // Saat menggulir ke #bagian, sisakan ruang untuk navbar yang menempel di atas.
    inject(ViewportScroller).setOffset([0, 80]);
  }
}
