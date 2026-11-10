/**
 * Responsive <picture> for uploaded attachments: the browser picks AVIF, then WebP, then the
 * original. loading="lazy" + decoding="async" keep off-screen images from blocking the page.
 */
export function Picture({
  alt,
  avif,
  webp,
  fallback,
  width,
  height,
  className,
}: {
  alt: string;
  avif?: string;
  webp?: string;
  fallback: string;
  width: number;
  height: number;
  className?: string;
}) {
  return (
    <picture>
      {avif && <source srcSet={avif} type="image/avif" />}
      {webp && <source srcSet={webp} type="image/webp" />}
      <img src={fallback} alt={alt} width={width} height={height} loading="lazy" decoding="async" className={className} />
    </picture>
  );
}
