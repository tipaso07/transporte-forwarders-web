"use client";

import { useId, useState } from "react";

const minimumLength = 12;
const maximumLength = 256;
const passwordRules = [
  { label: "Mínimo 12 caracteres", passes: (value: string) => value.length >= minimumLength },
  { label: "Una mayúscula", passes: (value: string) => /[A-Z]/.test(value) },
  { label: "Una minúscula", passes: (value: string) => /[a-z]/.test(value) },
  { label: "Un número", passes: (value: string) => /[0-9]/.test(value) },
  { label: "Un símbolo", passes: (value: string) => /[^A-Za-z0-9]/.test(value) },
  { label: "Cuatro caracteres distintos", passes: (value: string) => new Set(value.split("")).size >= 4 },
];

export default function NewPasswordFields({
  name = "password",
  label = "Contraseña",
  confirmationLabel = "Confirmar contraseña",
}: {
  name?: "password" | "next";
  label?: string;
  confirmationLabel?: string;
}) {
  const id = useId();
  const [password, setPassword] = useState("");
  const [showRules, setShowRules] = useState(false);
  const [confirmation, setConfirmation] = useState("");
  const matches = password === confirmation;
  const metCount = passwordRules.filter(rule => rule.passes(password)).length;

  return (
    <>
      <label htmlFor={id}>{label}</label>
      <input
        id={id}
        name={name}
        type="password"
        autoComplete="new-password"
        required
        minLength={minimumLength}
        maxLength={maximumLength}
        aria-describedby={showRules ? id + "-rules" : undefined}
        onFocus={() => setShowRules(true)}
        onChange={event => {
          setShowRules(true);
          setPassword(event.target.value);
        }}
      />
      {showRules && (
        <div className="passwordRules" id={id + "-rules"}>
          <p aria-live="polite">
            {metCount === passwordRules.length
              ? "Cumple todos los requisitos."
              : metCount + " de " + passwordRules.length + " requisitos cumplidos"}
          </p>
          <ul>
            {passwordRules.map(({ label, passes }) => {
              const met = passes(password);
              return (
                <li key={label} data-met={met}>
                  <span role="img" aria-label={met ? "Cumplido" : "Pendiente"}>{met ? "✓" : "○"}</span>
                  {label}
                </li>
              );
            })}
          </ul>
        </div>
      )}
      <label htmlFor={id + "-confirm"}>{confirmationLabel}</label>
      <input
        id={id + "-confirm"}
        name="confirm"
        type="password"
        autoComplete="new-password"
        required
        minLength={minimumLength}
        maxLength={maximumLength}
        aria-invalid={confirmation ? !matches : undefined}
        aria-describedby={id + "-match"}
        onChange={event => setConfirmation(event.target.value)}
      />
      <span id={id + "-match"} className="passwordMatch" aria-live="polite" data-met={matches}>
        {confirmation && (matches ? "Las contraseñas coinciden." : "Las contraseñas aún no coinciden.")}
      </span>
    </>
  );
}
