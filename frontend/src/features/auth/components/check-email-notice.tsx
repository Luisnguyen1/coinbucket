import { Link } from '@tanstack/react-router'
import { MailCheck } from 'lucide-react'

import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function CheckEmailNotice({ email }: { email: string }) {
  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <MailCheck className="size-8 text-primary" />
        <CardTitle className="text-xl">Check your email</CardTitle>
        <CardDescription>
          We sent a verification link to{' '}
          <span className="font-medium text-foreground">{email}</span>. Open it to finish setting up
          your account.
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3">
        <p className="text-sm text-muted-foreground">
          The link expires in 24 hours. If you do not see the message, check your spam folder.
        </p>
        <Link to="/login" className={buttonVariants({ variant: 'outline' })}>
          Back to log in
        </Link>
      </CardContent>
    </Card>
  )
}
