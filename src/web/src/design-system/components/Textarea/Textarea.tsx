import type { TextareaHTMLAttributes } from 'react'
import { Field } from '../Field/Field'
import type { FieldChrome } from '../Field/Field'
import styles from './Textarea.module.css'

export interface TextareaProps extends Omit<TextareaHTMLAttributes<HTMLTextAreaElement>, 'id' | 'aria-invalid'>, FieldChrome {}

export function Textarea({ label, hideLabel, hint, error, className, ...rest }: TextareaProps) {
  return (
    <Field label={label} hideLabel={hideLabel} hint={hint} error={error} className={className}>
      {({ id, describedBy, invalid }) => <textarea id={id} rows={3} className={`ds-control ${styles.textarea ?? ''}`} aria-describedby={describedBy} aria-invalid={invalid || undefined} {...rest} />}
    </Field>
  )
}
