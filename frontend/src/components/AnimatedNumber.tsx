import { useEffect, useRef, useState } from "react";

interface Props {
  value: number;
  decimals?: number;
  suffix?: string;
  prefix?: string;
  className?: string;
}

export default function AnimatedNumber({
  value,
  decimals = 0,
  suffix = "",
  prefix = "",
  className = "",
}: Props) {
  const [display, setDisplay] = useState(value);
  const [pop, setPop] = useState(false);
  const prevRef = useRef(value);

  useEffect(() => {
    const startVal = prevRef.current;
    const endVal = value;
    if (startVal === endVal) return;

    setPop(true);
    const popTimer = window.setTimeout(() => setPop(false), 380);

    const duration = 420;
    const startTime = performance.now();
    let rafId = 0;

    const step = (now: number) => {
      const t = Math.min(1, (now - startTime) / duration);
      // easeOutBack-like smooth overshoot settle
      const eased = 1 - Math.pow(1 - t, 3);
      const current = startVal + (endVal - startVal) * eased;
      setDisplay(current);
      if (t < 1) {
        rafId = window.requestAnimationFrame(step);
      } else {
        setDisplay(endVal);
        prevRef.current = endVal;
      }
    };

    rafId = window.requestAnimationFrame(step);
    return () => {
      window.cancelAnimationFrame(rafId);
      window.clearTimeout(popTimer);
      prevRef.current = endVal;
    };
  }, [value]);

  const formatted =
    decimals > 0
      ? display.toFixed(decimals)
      : Number.isInteger(value)
      ? Math.round(display).toString()
      : (Math.round(display * 10) / 10).toString();

  return (
    <span className={`anim-num ${pop ? "anim-num-pop" : ""} ${className}`}>
      {prefix}
      {formatted}
      {suffix}
    </span>
  );
}
