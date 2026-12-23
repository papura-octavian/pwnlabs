import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

// Form-level check: the two password controls must hold the same text.
// It runs on the whole group because it needs both values at once.
export function passwordsMatch(password: string, confirmation: string): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null =>
    group.get(password)?.value === group.get(confirmation)?.value ? null : { passwordMismatch: true };
}
