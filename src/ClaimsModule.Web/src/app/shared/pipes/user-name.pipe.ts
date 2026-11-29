import { inject, Pipe, PipeTransform } from '@angular/core';
import { UserDirectory } from '../../core/auth/user-directory.service';

/** User id → display name. Impure so names appear once the directory has loaded (a cheap map lookup). */
@Pipe({ name: 'userName', pure: false })
export class UserNamePipe implements PipeTransform {
  private readonly directory = inject(UserDirectory);

  transform(userId: string | null | undefined): string {
    return this.directory.nameOf(userId);
  }
}
