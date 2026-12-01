import { Pipe, PipeTransform } from '@angular/core';
import { ClaimStatus } from '../core/api.models';
import { eventLabel, formatDate, formatDateTime, formatMoney, statusLabel } from '../core/format';

@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(amount: number | null | undefined, currency: string): string {
    return formatMoney(amount, currency);
  }
}

@Pipe({ name: 'ctDate' })
export class DatePipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    return formatDate(value);
  }
}

@Pipe({ name: 'ctDateTime' })
export class DateTimePipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    return formatDateTime(value);
  }
}

@Pipe({ name: 'statusLabel' })
export class StatusLabelPipe implements PipeTransform {
  transform(status: ClaimStatus): string {
    return statusLabel(status);
  }
}

@Pipe({ name: 'eventLabel' })
export class EventLabelPipe implements PipeTransform {
  transform(type: string): string {
    return eventLabel(type);
  }
}
