import { Injectable } from '@angular/core';
import { Params } from '@angular/router';

/** Remembers the list filters so "Back to tasks" returns to the same view. */
@Injectable({ providedIn: 'root' })
export class TaskListState {
  params: Params = {};
}