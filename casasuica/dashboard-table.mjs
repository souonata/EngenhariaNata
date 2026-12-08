const STORAGE_KEY = 'casa-suica-column-widths-v1';

export function bindResearchTable({ table, scroller, scrollbar, toolbar, previous, next, reset, storage }) {
    const spacer = scrollbar?.firstElementChild;
    if (!table || !scroller || !spacer) return;

    const view = table.ownerDocument.defaultView;
    const handles = new Map([...table.querySelectorAll('[data-column-resize]')].map(handle => [handle.dataset.columnResize, handle]));
    const columns = [...table.querySelectorAll('col[data-column]')].map(element => {
        const key = element.dataset.column;
        const minWidth = Number(element.dataset.minWidth) || 64;
        const defaultWidth = Math.max(minWidth, Number(element.dataset.width) || minWidth);
        return { element, key, minWidth, defaultWidth, handle: handles.get(key), width: defaultWidth };
    });
    const pinnedColumn = columns.find(column => column.key === 'town');
    const preferred = new Map();
    try {
        const values = JSON.parse(storage?.getItem(STORAGE_KEY) || '{}');
        for (const [key, width] of Object.entries(values ?? {})) {
            if (Number.isFinite(width) && width > 0) preferred.set(key, width);
        }
    } catch { /* The table remains usable when storage is disabled. */ }

    let viewportWidth;
    let drag;

    function maximumWidth(column) {
        return column === pinnedColumn && viewportWidth > 0 ? Math.min(960, Math.max(1, Math.floor(viewportWidth / 2))) : 960;
    }

    function boundedWidth(column, width) {
        const maximum = maximumWidth(column);
        return Math.round(Math.max(Math.min(column.minWidth, maximum), Math.min(maximum, width)));
    }

    function syncScrollPosition() {
        const left = scroller.scrollLeft;
        const limit = scroller.scrollWidth - scroller.clientWidth;
        if (scrollbar.scrollLeft !== left) scrollbar.scrollLeft = left;
        if (previous) previous.disabled = left < 1;
        if (next) next.disabled = limit - left < 1;
    }

    function syncScrollbar() {
        const overflow = scroller.clientWidth > 0 && scroller.scrollWidth - scroller.clientWidth > 1;
        (toolbar ?? scrollbar).hidden = !overflow;
        if (overflow) spacer.style.width = `${scroller.scrollWidth + scrollbar.clientWidth - scroller.clientWidth}px`;
        if (reset) reset.disabled = preferred.size === 0;
        syncScrollPosition();
    }

    function drawWidths() {
        for (const column of columns) {
            const { element, handle, width, minWidth } = column;
            element.style.width = `${width}px`;
            if (handle) {
                const maximum = maximumWidth(column);
                handle.setAttribute('aria-valuemin', Math.min(minWidth, maximum));
                handle.setAttribute('aria-valuemax', Math.max(maximum, width));
                handle.setAttribute('aria-valuenow', width);
            }
        }
        if (pinnedColumn) scroller.style.scrollPaddingInlineStart = `${pinnedColumn.width}px`;
        const total = columns.reduce((sum, column) => sum + column.width, 0);
        table.style.width = `${total}px`;
        table.style.minWidth = table.style.width;
        syncScrollbar();
    }

    function fitViewport() {
        viewportWidth = scroller.clientWidth;
        for (const column of columns) {
            const width = preferred.get(column.key) ?? column.defaultWidth;
            column.width = boundedWidth(column, width);
        }
        const flexible = columns.filter(column => !preferred.has(column.key));
        const spare = Math.max(0, viewportWidth - columns.reduce((sum, column) => sum + column.width, 0));
        flexible.forEach((column, index) => {
            column.width += Math.floor(spare / flexible.length) + Number(index < spare % flexible.length);
        });
        drawWidths();
    }

    function setWidth(column, width) {
        const nextWidth = boundedWidth(column, width);
        if (nextWidth === column.width) return false;
        column.width = nextWidth;
        drawWidths();
        return true;
    }

    function saveWidth(column) {
        preferred.set(column.key, column.width);
        try { storage?.setItem(STORAGE_KEY, JSON.stringify(Object.fromEntries(preferred))); }
        catch { /* Keep the width for this visit. */ }
        if (reset) reset.disabled = false;
    }

    for (const column of columns) {
        const { handle } = column;
        if (!handle) continue;
        handle.addEventListener('pointerdown', event => {
            if (drag || event.button !== 0 || event.isPrimary === false) return;
            event.preventDefault();
            handle.focus({ preventScroll: true });
            drag = { column, pointerId: event.pointerId, startX: event.clientX, startWidth: column.width };
            table.classList.add('resizing-column');
            try { handle.setPointerCapture?.(event.pointerId); }
            catch { /* The window listeners also receive pointer movement. */ }
        });
        handle.addEventListener('keydown', event => {
            if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
            event.preventDefault();
            const step = event.shiftKey ? 48 : 16;
            const nextWidth = column.width + (event.key === 'ArrowRight' ? step : -step);
            if (setWidth(column, nextWidth)) saveWidth(column);
        });
    }

    view.addEventListener('pointermove', event => {
        if (!drag || drag.pointerId !== event.pointerId) return;
        setWidth(drag.column, drag.startWidth + event.clientX - drag.startX);
    });

    function finishDrag(event) {
        if (!drag || drag.pointerId !== event.pointerId) return;
        if (drag.column.width !== drag.startWidth) saveWidth(drag.column);
        drag = undefined;
        table.classList.remove('resizing-column');
        refresh();
    }
    view.addEventListener('pointerup', finishDrag);
    view.addEventListener('pointercancel', finishDrag);
    table.addEventListener('lostpointercapture', finishDrag);

    reset?.addEventListener('click', () => {
        preferred.clear();
        try { storage?.removeItem(STORAGE_KEY); }
        catch { /* Keep the reset for this visit. */ }
        fitViewport();
    });

    scroller.addEventListener('scroll', syncScrollPosition, { passive: true });
    scrollbar.addEventListener('scroll', () => {
        if (scroller.scrollLeft !== scrollbar.scrollLeft) scroller.scrollLeft = scrollbar.scrollLeft;
        syncScrollPosition();
    }, { passive: true });
    const step = direction => {
        scroller.scrollLeft += direction * Math.floor(scroller.clientWidth * 0.6);
        syncScrollPosition();
    };
    previous?.addEventListener('click', () => step(-1));
    next?.addEventListener('click', () => step(1));

    function refresh() {
        if (!drag && viewportWidth !== scroller.clientWidth) fitViewport();
        else syncScrollbar();
    }
    if (view.ResizeObserver) {
        const observer = new view.ResizeObserver(refresh);
        observer.observe(scroller);
        observer.observe(table);
    }
    view.addEventListener('resize', refresh);
    fitViewport();
}
