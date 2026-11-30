import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

export function fechaCalendarioValidaValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (value === null || value === undefined || value === '') {
    return null;
  }

  if (typeof value === 'string') {
    const regex = /^\d{4}-\d{2}-\d{2}$/;
    if (!regex.test(value)) {
      return { fechaInvalida: true };
    }

    const [anioStr, mesStr, diaStr] = value.split('-');
    const anio = parseInt(anioStr, 10);
    const mes = parseInt(mesStr, 10);
    const dia = parseInt(diaStr, 10);

    const fecha = new Date(anio, mes - 1, dia);
    if (
      fecha.getFullYear() !== anio ||
      fecha.getMonth() !== mes - 1 ||
      fecha.getDate() !== dia
    ) {
      return { fechaInvalida: true };
    }
  } else if (value instanceof Date && isNaN(value.getTime())) {
    return { fechaInvalida: true };
  }

  return null;
}

export function enteroEnRangoValidator(min: number, max: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const raw = control.value;
    if (raw === null || raw === undefined || raw === '') {
      return null; // Validators.required se encarga de vacío
    }

    const numero = Number(raw);
    if (Number.isNaN(numero) || !Number.isInteger(numero)) {
      return { noEntero: true };
    }

    if (numero < min || numero > max) {
      return { fueraDeRango: { min, max, actual: numero } };
    }

    return null;
  };
}