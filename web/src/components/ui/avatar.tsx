import Image from "next/image";
import { initials } from "@/lib/format";

/**
 * Avatar via next/image: explicit size (no layout shift) and lazy-loaded (off-screen rows in
 * long tables are not downloaded until scrolled into view). Files uploaded to the CRM are
 * already re-encoded to WebP/AVIF by the background worker, so they skip a second optimisation
 * pass; any other remote image is converted to AVIF/WebP by the Next.js optimizer.
 */
export function Avatar({ name, src, size = 32 }: { name: string; src?: string; size?: number }) {
  if (src) {
    return (
      <Image
        src={src}
        alt={name}
        width={size}
        height={size}
        className="rounded-full object-cover"
        loading="lazy"
        unoptimized={src.includes("/files/")}
      />
    );
  }

  return (
    <span
      aria-hidden
      style={{ width: size, height: size }}
      className="inline-flex shrink-0 items-center justify-center rounded-full bg-indigo-100 text-xs font-semibold text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300"
    >
      {initials(name)}
    </span>
  );
}
