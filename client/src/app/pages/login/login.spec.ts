import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Login } from './login';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

describe('Login', () => {
  let component: Login;
  let fixture: ComponentFixture<Login>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(Login);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('writes the class code with its line while it is typed', async () => {
    const input: HTMLInputElement = fixture.nativeElement.querySelector('#class-code');
    for (const [typed, shown] of [['k7x', 'K7X'], ['K7X9', 'K7X-9'], ['K7X-', 'K7X'], ['k7x 9qm', 'K7X-9QM']]) {
      input.value = typed;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
      expect(input.value).toBe(shown);
    }
  });
});
