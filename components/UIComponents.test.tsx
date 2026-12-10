// @vitest-environment jsdom
import '@testing-library/jest-dom/vitest';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Badge, Button, Modal, StarRating } from './UIComponents';

afterEach(cleanup);

describe('UI components', () => {
  it('renders a disabled button with its selected variant and size', () => {
    render(<Button variant="danger" size="sm" disabled>Remove</Button>);

    const button = screen.getByRole('button', { name: 'Remove' });
    expect(button).toBeDisabled();
    expect(button.className).toContain('bg-red-600');
    expect(button.className).toContain('text-xs');
  });

  it('renders a badge with the requested color', () => {
    render(<Badge color="green">Verified</Badge>);

    const badge = screen.getByText('Verified');
    expect(badge.className).toContain('bg-green-100');
    expect(badge.className).toContain('text-green-800');
  });

  it('does not render a closed modal and closes an open modal on button click', () => {
    const onClose = vi.fn();
    const { rerender } = render(<Modal isOpen={false} onClose={onClose} title="Details">Document</Modal>);
    expect(screen.queryByText('Details')).not.toBeInTheDocument();

    rerender(<Modal isOpen onClose={onClose} title="Details">Document</Modal>);
    expect(screen.getByRole('heading', { name: 'Details' })).toBeInTheDocument();
    expect(screen.getByText('Document')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button'));
    expect(onClose).toHaveBeenCalledOnce();
  });

  it('renders five rating stars and the numeric rating', () => {
    const { container } = render(<StarRating rating={2.5} />);

    expect(container.querySelectorAll('svg')).toHaveLength(5);
    expect(screen.getByText('(2.5)')).toBeInTheDocument();
  });
});
