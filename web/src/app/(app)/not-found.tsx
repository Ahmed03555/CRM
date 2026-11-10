import Link from "next/link";

export default function NotFound() {
  return (
    <div className="py-24 text-center">
      <h1 className="text-2xl font-semibold">Not found</h1>
      <p className="mt-2 text-slate-500">The record does not exist or was deleted.</p>
      <Link href="/" className="mt-6 inline-block text-indigo-600 hover:underline">Back to dashboard</Link>
    </div>
  );
}
