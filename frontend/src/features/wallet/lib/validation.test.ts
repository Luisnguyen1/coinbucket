import { checkWithdrawAmount, isValidAddress, maxWithdrawable, totalDeduction } from './validation'

describe('withdraw validation', () => {
  describe('address shape per network', () => {
    it('accepts BTC bech32 and rejects EVM shapes', () => {
      expect(isValidAddress('BTC', 'bc1qxy2kgdygjrsqtzq2n0yrf2493p83kkfjhx0wlh')).toBe(true)
      expect(isValidAddress('BTC', '0x71C7656EC7ab88b098defB751B7401B5f6d8976F')).toBe(false)
      expect(isValidAddress('BTC', '')).toBe(false)
    })

    it('accepts EVM addresses on ETH and BSC only', () => {
      const evm = '0x71c7656ec7ab88b098defb751b7401b5f6d8976f'
      expect(isValidAddress('ETH', evm)).toBe(true)
      expect(isValidAddress('BSC', evm.toUpperCase())).toBe(true)
      expect(isValidAddress('ETH', 'bc1qxy2kgdygjrsqtzq2n0yrf2493p83kkfjhx0wlh')).toBe(false)
      expect(isValidAddress('ETH', '0x123')).toBe(false)
    })

    it('accepts Base58Check T-addresses on TRON', () => {
      expect(isValidAddress('TRON', 'TQrY8tryqsYVnWdgcPQrE1DkbSAbnMbPGA')).toBe(true)
      expect(isValidAddress('TRON', '0x71C7656EC7ab88b098defB751B7401B5f6d8976F')).toBe(false)
    })

    it('uses a length window for unknown networks', () => {
      expect(isValidAddress('SOL', 'a'.repeat(40))).toBe(true)
      expect(isValidAddress('SOL', 'short')).toBe(false)
    })
  })

  describe('amount checks (fee charged on top)', () => {
    it('flags empty, invalid and non-positive amounts', () => {
      const base = { minWithdraw: 0.0001, withdrawFee: 0.00004, available: 1 }
      expect(checkWithdrawAmount({ ...base, amount: '' })).toEqual({ ok: false, reason: 'empty' })
      expect(checkWithdrawAmount({ ...base, amount: 'abc' })).toEqual({
        ok: false,
        reason: 'invalid',
      })
      expect(checkWithdrawAmount({ ...base, amount: '0' })).toEqual({
        ok: false,
        reason: 'invalid',
      })
      expect(checkWithdrawAmount({ ...base, amount: '-1' })).toEqual({
        ok: false,
        reason: 'invalid',
      })
    })

    it('rejects amounts below the network minimum', () => {
      const check = checkWithdrawAmount({
        amount: '0.00005',
        minWithdraw: 0.0001,
        withdrawFee: 0.00004,
        available: 1,
      })
      expect(check).toEqual({ ok: false, reason: 'belowMin' })
    })

    it('rejects amount + fee above the available balance', () => {
      // available 0.001, fee 0.00004 → max amount is 0.00096
      const tooMuch = checkWithdrawAmount({
        amount: '0.001',
        minWithdraw: 0.0001,
        withdrawFee: 0.00004,
        available: 0.001,
      })
      expect(tooMuch).toEqual({ ok: false, reason: 'insufficient' })

      const fits = checkWithdrawAmount({
        amount: '0.00096',
        minWithdraw: 0.0001,
        withdrawFee: 0.00004,
        available: 0.001,
      })
      expect(fits).toEqual({ ok: true })
    })
  })

  describe('max + total math', () => {
    it('max = available - fee, floored to zero when the fee eats the balance', () => {
      expect(maxWithdrawable(0.001, 0.00004)).toBe('0.00096')
      expect(maxWithdrawable(0.00002, 0.00004)).toBe('0')
    })

    it('truncates to 8dp so the string stays wire-safe', () => {
      expect(maxWithdrawable(0.123456789123, 0)).toBe('0.12345678')
    })

    it('total deduction adds the fee with exact decimal math', () => {
      expect(totalDeduction('0.00096', 0.00004)).toBe('0.001')
      expect(totalDeduction('bad', 1)).toBe('')
    })
  })
})
