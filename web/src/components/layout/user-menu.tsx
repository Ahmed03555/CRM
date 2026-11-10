import { getCurrentUser } from "@/lib/api/server";
import { Avatar } from "@/components/ui/avatar";
import { LogoutButton } from "./logout-button";

/** Reads the session → rendered behind a Suspense boundary so it never blocks the page shell. */
export async function UserMenu() {
  const user = await getCurrentUser();

  return (
    <div className="flex items-center gap-3">
      <div className="hidden text-right text-sm sm:block">
        <p className="font-medium leading-tight">{user.fullName}</p>
        <p className="text-xs text-slate-500">{user.role}</p>
      </div>
      <Avatar name={user.fullName} />
      <LogoutButton />
    </div>
  );
}
